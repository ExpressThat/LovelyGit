using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;

namespace LovelyGit.Tests.Git.WorkingTree;

public sealed class GitIgnoreEditSafetyTests
{
    [Theory]
    [InlineData("change")]
    [InlineData("cancel")]
    [InlineData("lock")]
    [InlineData("create")]
    [InlineData("remove")]
    public async Task InterruptionPreservesConcurrentChangesAndAllowsRetry(string scenario)
    {
        using var root = TemporaryDirectory.Create("lovelygit-ignore-race-");
        var paths = Paths(root.Path);
        var file = Path.Combine(root.Path, ".gitignore");
        var pending = file + ".lock";
        var service = new GitIgnoreService();
        const string original = "/alpha\n";
        const string concurrent = "/bravo\n";
        if (scenario != "create") File.WriteAllText(file, original);
        var timestamp = File.GetLastWriteTimeUtc(file);
        if (scenario == "lock") File.WriteAllText(pending, "other process");
        using var cancellation = new CancellationTokenSource();
        var changed = false;
        ValueTask<GitRepositoryPaths> Resolve(CancellationToken token)
        {
            if (!changed && File.Exists(pending))
            {
                changed = true;
                if (scenario == "cancel") cancellation.Cancel();
                if (scenario == "remove") File.Delete(file);
                if (scenario is "change" or "create") File.WriteAllText(file, concurrent);
                if (scenario == "change") File.SetLastWriteTimeUtc(file, timestamp);
            }
            token.ThrowIfCancellationRequested();
            return ValueTask.FromResult(paths);
        }

        Task Write() => service.AddExactPathAsync(Resolve, "build", GitIgnoreTarget.Shared, cancellation.Token);
        if (scenario == "cancel") await Assert.ThrowsAnyAsync<OperationCanceledException>(Write);
        else
        {
            var error = await Assert.ThrowsAnyAsync<IOException>(Write);
            Assert.Contains(scenario == "lock" ? ".lock" : "changed", error.Message);
        }
        var expected = scenario is "change" or "create" ? concurrent : scenario == "remove" ? "" : original;
        if (scenario == "remove") Assert.False(File.Exists(file));
        else Assert.Equal(expected, File.ReadAllText(file));
        if (scenario == "lock")
        {
            Assert.Equal("other process", File.ReadAllText(pending));
            File.Delete(pending);
        }
        Assert.False(File.Exists(pending));

        var (result, _) = await service.AddExactPathAsync(
            _ => ValueTask.FromResult(paths), "build", GitIgnoreTarget.Shared, default);
        Assert.True(result.Added);
        Assert.Equal(expected + "/build", File.ReadAllText(file).TrimEnd());
    }

    [Fact]
    public async Task AWaitingEditCannotUseTheFirstCheckoutAfterItsTabMoves()
    {
        using var first = TemporaryDirectory.Create("lovelygit-ignore-first-");
        using var second = TemporaryDirectory.Create("lovelygit-ignore-second-");
        var original = Paths(first.Path);
        var other = Paths(second.Path);
        var service = new GitIgnoreService();
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstCall = true;
        async ValueTask<GitRepositoryPaths> Hold(CancellationToken token)
        {
            if (!firstCall)
            {
                entered.TrySetResult();
                await release.Task.WaitAsync(TimeSpan.FromSeconds(5), token);
            }
            firstCall = false;
            return other;
        }

        var blocking = service.AddExactPathAsync(Hold, "other", GitIgnoreTarget.Local, default);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var current = original with { GitDirectory = other.GitDirectory };
        var waiting = service.AddExactPathAsync(
            _ => ValueTask.FromResult(current), "ignored", GitIgnoreTarget.Local, default);
        Assert.False(waiting.IsCompleted);
        current = other;
        release.SetResult();
        await blocking;
        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() => waiting);
        Assert.Contains("checkout changed", failure.Message);
        Assert.False(File.Exists(Path.Combine(first.Path, ".gitignore")));
        Assert.False(File.Exists(Path.Combine(second.Path, ".gitignore")));
        Assert.Equal("/other", File.ReadAllText(Path.Combine(other.GitDirectory, "info", "exclude")).TrimEnd());
    }

    [Fact]
    public async Task AnUnrelatedEditFinishesWhileLinkedWorktreesWaitForTheSameExcludeFile()
    {
        using var first = TemporaryDirectory.Create("lovelygit-ignore-owner-");
        using var second = TemporaryDirectory.Create("lovelygit-ignore-neighbor-");
        var original = Paths(first.Path);
        var other = Paths(second.Path);
        var linked = other with { GitDirectory = original.GitDirectory };
        var service = new GitIgnoreService();
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = 0;
        async ValueTask<GitRepositoryPaths> Hold(CancellationToken token)
        {
            if (++calls == 2)
            {
                entered.SetResult();
                await release.Task.WaitAsync(TimeSpan.FromSeconds(10), token);
            }
            return original;
        }

        var blocking = service.AddExactPathAsync(Hold, "one", GitIgnoreTarget.Local, default);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        try
        {
            using var cancel = new CancellationTokenSource();
            var waiting = service.AddExactPathAsync(
                _ => ValueTask.FromResult(linked), "two", GitIgnoreTarget.Local, cancel.Token);
            Assert.False(waiting.IsCompleted);
            cancel.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting);
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            await service.AddExactPathAsync(
                _ => ValueTask.FromResult(other), "three", GitIgnoreTarget.Local, deadline.Token);
            Assert.Equal("/three", Assert.Single(File.ReadAllLines(Path.Combine(other.GitDirectory, "info", "exclude"))));
        }
        finally
        {
            release.TrySetResult();
            await blocking;
        }
        Assert.Equal("/one", Assert.Single(File.ReadAllLines(Path.Combine(original.GitDirectory, "info", "exclude"))));
    }

    [Fact]
    public async Task AChangedLockFileCannotBecomeTheIgnoreFile()
    {
        using var root = TemporaryDirectory.Create("lovelygit-ignore-candidate-");
        var paths = Paths(root.Path);
        var file = Path.Combine(root.Path, ".gitignore");
        File.WriteAllText(file, "tracked\n");
        var pending = file + ".lock";
        var edited = false;
        ValueTask<GitRepositoryPaths> Resolve(CancellationToken token)
        {
            if (!edited && File.Exists(pending))
            {
                edited = true;
                File.WriteAllText(pending, "other writer");
            }
            return ValueTask.FromResult(paths);
        }

        var failure = await Assert.ThrowsAnyAsync<IOException>(() =>
            new GitIgnoreService().AddExactPathAsync(Resolve, "build", GitIgnoreTarget.Shared, default));
        Assert.Contains("changed", failure.Message);
        Assert.Equal("tracked\n", File.ReadAllText(file));
        Assert.Equal("other writer", File.ReadAllText(pending));
    }

    [Fact]
    public async Task AChangeAfterPublicationReportsThePartialOutcomeWithoutReplayingTheEdit()
    {
        using var root = TemporaryDirectory.Create("lovelygit-ignore-after-");
        var paths = Paths(root.Path);
        var file = Path.Combine(root.Path, ".gitignore");
        var service = new GitIgnoreService();
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.AddExactPathAsync(_ => File.Exists(file)
                ? throw new InvalidOperationException("disconnected")
                : ValueTask.FromResult(paths), "build", GitIgnoreTarget.Shared, default));
        Assert.Contains("may have changed", error.Message);
        Assert.Contains("disconnected", error.Message);
        var (retry, _) = await service.AddExactPathAsync(
            _ => ValueTask.FromResult(paths), "build", GitIgnoreTarget.Shared, default);
        Assert.False(retry.Added);
        Assert.Equal("/build", Assert.Single(File.ReadAllLines(file)));
    }

    [Fact]
    public async Task CancellationAndInvalidTargetFailBeforeResolvingOrCreatingFiles()
    {
        using var root = TemporaryDirectory.Create("lovelygit-ignore-validation-");
        var service = new GitIgnoreService();
        ResolveSavedCheckout never = _ => throw new InvalidOperationException("Unexpected discovery");
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            service.AddExactPathAsync(never, "test", (GitIgnoreTarget)99, default));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            service.AddExactPathAsync(never, "test", GitIgnoreTarget.Shared, new CancellationToken(true)));
        Assert.Empty(Directory.EnumerateFileSystemEntries(root.Path));
    }

    private static GitRepositoryPaths Paths(string root)
    {
        var git = Directory.CreateDirectory(Path.Combine(root, ".git")).FullName;
        return new GitRepositoryPaths(git, git, root);
    }
}
