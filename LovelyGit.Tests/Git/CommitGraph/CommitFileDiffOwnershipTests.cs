using ExpressThat.LovelyGit.Services.Git.CommitGraph;
using ExpressThat.LovelyGit.Services.Git.CommitGraph.Models;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

namespace LovelyGit.Tests.Git.CommitGraph;

public sealed class CommitFileDiffOwnershipTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FailedFinalCheckPublishesNeitherDiffNorReusableSource(bool comparison)
    {
        using var fixture = RepositoryFixture.Create();
        var paths = await GitRepositoryDiscovery.ResolveRepositoryPathsAsync(fixture.Path, default);
        var reference = comparison ? await Parent(fixture) : null;
        var key = new CommitDiffKey(Guid.NewGuid(), fixture.CommitId.Value, "sample.txt",
            CommitDiffViewMode.SideBySide, false, RepositoryFixture.Previous);
        var checks = 0;
        var source = await CommitDetailsSource.OpenSavedAsync(_ =>
        {
            if (++checks == (comparison ? 2 : 3)) throw new IOException("The drive disconnected");
            return ValueTask.FromResult(paths);
        }, default);
        var saves = 0;
        var cache = new FakeCache
        {
            Save = (_, _) =>
            {
                Interlocked.Increment(ref saves);
                return Task.CompletedTask;
            },
        };
        using var service = new CommitFileDiffService(cache, true);
        var error = await Assert.ThrowsAsync<IOException>(() =>
            service.ReadDiffAsync(source, key, 0, reference, default));
        Assert.Equal("The drive disconnected", error.Message);
        Assert.Equal(0, Volatile.Read(ref saves));

        var git = Path.Combine(fixture.Path, ".git");
        var away = Path.Combine(fixture.Path, "away");
        Directory.Move(git, away);
        await Assert.ThrowsAnyAsync<IOException>(() =>
            service.ReadDiffAsync(new CommitDetailsSource(fixture.Path), key, 0, reference, default));
        Assert.False(Directory.Exists(git));
        Assert.Equal(0, Volatile.Read(ref saves));
        Directory.Move(away, git);
        var retry = await service.ReadDiffAsync(source, key, 0, reference, default);
        Assert.Contains(retry.Lines, row => row.OldText == "legacy");
        Assert.Equal("Renamed", retry.Status);
    }

    [Fact]
    public async Task CacheMissThatFinishesLateUsesTheOtherReadersPendingSave()
    {
        using var fixture = RepositoryFixture.Create();
        var lookup = new TaskCompletionSource<CommitFileDiffResponse?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var save = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var reads = 0;
        var writes = 0;
        var cache = new FakeCache
        {
            Lookup = _ => ++reads == 1 ? lookup.Task : Task.FromResult<CommitFileDiffResponse?>(null),
            Save = (_, _) =>
            {
                Interlocked.Increment(ref writes);
                entered.TrySetResult();
                return save.Task;
            },
        };
        using var service = new CommitFileDiffService(cache, true);
        Task<CommitFileDiffResponse> Read() => service.GetCommitFileDiffAsync(Guid.Empty, fixture.Path,
            fixture.CommitId.Value, "sample.txt", CommitDiffViewMode.SideBySide, false, default);

        var late = Read();
        try
        {
            var immediate = await Read().WaitAsync(TimeSpan.FromSeconds(5));
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            lookup.SetResult(null);
            Assert.Same(immediate, await late.WaitAsync(TimeSpan.FromSeconds(5)));
            Assert.Contains(immediate.Lines, row => row.OldText == "before");
            Assert.Equal(1, Volatile.Read(ref writes));
        }
        finally
        {
            save.TrySetResult();
            lookup.TrySetResult(null);
        }
    }

    [Fact]
    public async Task ReturningToTheSameCommitCannotLoseOwnershipOfTheNewestPreparation()
    {
        using var fixture = RepositoryFixture.Create();
        var paths = await GitRepositoryDiscovery.ResolveRepositoryPathsAsync(fixture.Path, default);
        var id = Guid.NewGuid();
        var hash = fixture.CommitId.Value;
        var other = await Parent(fixture);
        var firstEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var lastEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseFirst = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseLast = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var checks = 0;
        async ValueTask<GitRepositoryPaths> Resolve(CancellationToken token)
        {
            switch (Interlocked.Increment(ref checks))
            {
                case 2:
                    firstEntered.TrySetResult();
                    await releaseFirst.Task.WaitAsync(TimeSpan.FromSeconds(5));
                    break;
                case 3:
                    lastEntered.TrySetResult();
                    await releaseLast.Task.WaitAsync(TimeSpan.FromSeconds(5));
                    break;
            }
            token.ThrowIfCancellationRequested();
            return paths;
        }

        var writes = 0;
        var cache = new FakeCache
        {
            Save = (_, _) =>
            {
                Interlocked.Increment(ref writes);
                return Task.CompletedTask;
            },
        };
        using var service = new CommitFileDiffService(cache, true);
        var source = await CommitDetailsSource.OpenSavedAsync(Resolve, default);
        Task Start(string commit) => service.StartPreparingCommitDiffs(id, source, commit,
            [new CommitChangedFile { Path = "sample.txt" }]);
        var first = Start(hash);
        Task last;
        try
        {
            await firstEntered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Same(first, Start(hash));
            _ = Start(other);
            last = Start(hash);
            releaseFirst.SetResult();
            await lastEntered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Same(last, Start(hash));
            service.CancelPreparingCommitDiffs(id, hash);
        }
        finally
        {
            releaseFirst.TrySetResult();
            releaseLast.TrySetResult();
        }
        await last.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(0, writes);
        Assert.Equal(0, cache.Clears);
        await Start(hash).WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(2, writes);
        Assert.Equal(hash, File.ReadAllText(Path.Combine(fixture.Path, ".git", "refs", "heads", "main")).Trim());
    }

    private static async Task<string> Parent(RepositoryFixture fixture)
    {
        using var repository = await LovelyGitRepository.OpenObjectDatabaseAsync(fixture.Path, default);
        var commit = await repository.GetCommitAsync(fixture.CommitId, default);
        return commit.GetParentHash(0).Value;
    }
}
