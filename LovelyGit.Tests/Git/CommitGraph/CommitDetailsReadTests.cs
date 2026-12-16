using ExpressThat.LovelyGit.Services.Git.CommitGraph;
using ExpressThat.LovelyGit.Services.Git.CommitGraph.Models;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using LovelyGit.Tests.Git.WorkingTree;

namespace LovelyGit.Tests.Git.CommitGraph;

public sealed class CommitDetailsReadTests
{
    [Theory]
    [InlineData("miss")]
    [InlineData("unavailable")]
    [InlineData("wrong hash")]
    public async Task RebuildsFromGitAfterOneFailedCacheLookup(string mode)
    {
        using var root = TemporaryDirectory.Create("lovelygit-details-rebuild-");
        var hash = InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(root.Path));
        var id = Guid.NewGuid();
        var reads = 0;
        CommitDetailsResponse? saved = null;
        var service = new CommitDetailsService((_, _, _) =>
        {
            reads++;
            if (mode == "unavailable") throw new IOException("Cache offline");
            return Task.FromResult<CommitDetailsResponse?>(mode == "miss" ? null :
                new CommitDetailsResponse { Hash = new string('c', 40), Subject = "Other" });
        }, (repositoryId, key, result, _) =>
        {
            Assert.Equal(id, repositoryId);
            Assert.Equal(hash, key);
            saved = result;
            return Task.CompletedTask;
        }, true);

        var details = await service.GetCommitDetailsAsync(id, root.Path, GitObjectId.Parse(hash), default);
        Assert.Equal(hash, details.Hash);
        Assert.Equal("Initial", details.Subject);
        Assert.Same(details, saved);
        Assert.Equal(1, reads);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CancellationAlwaysWinsOverCachedDetails(bool cancelBefore)
    {
        using var root = TemporaryDirectory.Create("lovelygit-details-cancel-");
        var hash = InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(root.Path));
        var id = Guid.NewGuid();
        using var stop = new CancellationTokenSource();
        var reads = 0;
        var cached = new CommitDetailsResponse { Hash = hash, Subject = "Initial" };
        var service = new CommitDetailsService((_, _, _) =>
        {
            reads++;
            stop.Cancel();
            return Task.FromResult<CommitDetailsResponse?>(cached);
        }, (_, _, _, _) => throw new InvalidOperationException("Unexpected save"), true);
        if (cancelBefore) stop.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            service.GetCommitDetailsAsync(id, root.Path, GitObjectId.Parse(hash), 0, stop.Token));
        Assert.Equal(cancelBefore ? 0 : 1, reads);
        var retry = await service.GetCommitDetailsAsync(id, root.Path, GitObjectId.Parse(hash), 0, default);
        Assert.Same(cached, retry);
    }

    [Fact]
    public async Task OneReadServesAnOverlappingBurstAndCancellationOnlyDetachesItsOwnWaiter()
    {
        using var root = TemporaryDirectory.Create("lovelygit-details-shared-");
        var hash = InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(root.Path));
        var id = Guid.NewGuid();
        using var stop = new CancellationTokenSource();
        var lookup = new TaskCompletionSource<CommitDetailsResponse?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var reads = 0;
        var writes = 0;
        var service = new CommitDetailsService((_, _, _) =>
        {
            Interlocked.Increment(ref reads);
            return lookup.Task;
        }, (_, _, _, _) =>
        {
            Interlocked.Increment(ref writes);
            return Task.CompletedTask;
        }, true);
        Task<CommitDetailsResponse> Read(CancellationToken token = default) =>
            service.GetCommitDetailsAsync(id, root.Path, GitObjectId.Parse(hash), token);
        var first = Read();
        var waiting = Read(stop.Token);
        var next = Read();
        stop.Cancel();
        try
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                waiting.WaitAsync(TimeSpan.FromSeconds(5)));
            Assert.False(first.IsCompleted);
            Assert.False(next.IsCompleted);
        }
        finally
        {
            lookup.SetResult(null);
        }
        Assert.True(waiting.IsCanceled);
        var built = await first;
        Assert.Equal(hash, built.Hash);
        Assert.Same(built, await next);
        Assert.Equal(1, reads);
        Assert.Equal(1, writes);
    }

    [Fact]
    public async Task CancelledOwnerLetsTheRemainingReaderRetryAndDoesNotBlockAnotherTab()
    {
        using var root = TemporaryDirectory.Create("lovelygit-details-owner-");
        var hash = InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(root.Path));
        var commit = GitObjectId.Parse(hash);
        var id = Guid.NewGuid();
        var other = Guid.NewGuid();
        var lookup = new TaskCompletionSource<CommitDetailsResponse?>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var stop = new CancellationTokenSource();
        var reads = 0;
        var service = new CommitDetailsService((repositoryId, _, _) =>
        {
            if (repositoryId == id && Interlocked.Increment(ref reads) == 1) return lookup.Task;
            return Task.FromResult<CommitDetailsResponse?>(new CommitDetailsResponse
            {
                Hash = hash,
                Subject = repositoryId == other ? "Other tab" : "Fresh",
            });
        }, (_, _, _, _) => throw new InvalidOperationException("Unexpected save"), true);

        var owner = service.GetCommitDetailsAsync(id, root.Path, commit, 0, stop.Token);
        var next = service.GetCommitDetailsAsync(id, root.Path, commit, 0, default);
        try
        {
            var independent = await service.GetCommitDetailsAsync(other, root.Path, commit, 0, default)
                .WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Equal("Other tab", independent.Subject);
            Assert.False(next.IsCompleted);
        }
        finally
        {
            stop.Cancel();
            lookup.SetResult(new CommitDetailsResponse { Hash = hash, Subject = "Stale" });
        }

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => owner);
        Assert.Equal("Fresh", (await next.WaitAsync(TimeSpan.FromSeconds(5))).Subject);
        Assert.Equal(2, reads);
    }

    [Fact]
    public async Task RecheckBeforePublicationDiscardsUnverifiedBuildsAndAllowsRetry()
    {
        using var root = TemporaryDirectory.Create("lovelygit-details-recheck-");
        var hash = InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(root.Path));
        var commit = GitObjectId.Parse(hash);
        var paths = await GitRepositoryDiscovery.ResolveRepositoryPathsAsync(root.Path, default);
        var id = Guid.NewGuid();
        var saved = new TaskCompletionSource<CommitDetailsResponse>(TaskCreationOptions.RunContinuationsAsynchronously);
        var reads = 0;
        var service = new CommitDetailsService((_, _, _) =>
        {
            reads++;
            return Task.FromResult<CommitDetailsResponse?>(null);
        }, (_, _, result, _) =>
        {
            saved.TrySetResult(result);
            return Task.CompletedTask;
        }, true);

        var checks = 0;
        ValueTask<GitRepositoryPaths> Resolve(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if (++checks == 3) throw new InvalidOperationException("Checkout changed after build");
            return ValueTask.FromResult(paths);
        }

        var source = await CommitDetailsSource.OpenSavedAsync(Resolve, default);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.GetCommitDetailsAsync(id, source, commit, 0, default));
        Assert.Equal("Checkout changed after build", error.Message);
        Assert.False(saved.Task.IsCompleted);
        var retry = await service.GetCommitDetailsAsync(id, source, commit, 0, default);
        Assert.Equal(hash, retry.Hash);
        Assert.Same(retry, await saved.Task.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.Equal(2, reads);
    }

    [Fact]
    public async Task SharedResultIsNotDeliveredToAReaderWhoseCheckoutChanged()
    {
        using var root = TemporaryDirectory.Create("lovelygit-details-join-");
        var hash = InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(root.Path));
        var commit = GitObjectId.Parse(hash);
        var paths = await GitRepositoryDiscovery.ResolveRepositoryPathsAsync(root.Path, default);
        var id = Guid.NewGuid();
        var checks = 0;
        var source = await CommitDetailsSource.OpenSavedAsync(
            _ => ValueTask.FromResult(++checks == 1 ? paths : paths with { WorkTreeDirectory = root.Path + "-moved" }),
            default);
        var lookup = new TaskCompletionSource<CommitDetailsResponse?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var service = new CommitDetailsService((_, _, _) => lookup.Task,
            (_, _, _, _) => throw new InvalidOperationException("Unexpected save"), true);
        var owner = service.GetCommitDetailsAsync(id, root.Path, commit, 0, default);
        var waiting = service.GetCommitDetailsAsync(id, source, commit, 0, default);
        var cached = new CommitDetailsResponse { Hash = hash, Subject = "Initial" };
        lookup.SetResult(cached);
        Assert.Same(cached, await owner);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            waiting.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.Contains("checkout changed", error.Message);
        Assert.Equal(2, checks);
    }
}
