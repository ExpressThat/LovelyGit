using ExpressThat.LovelyGit.Services.Git.Bisect;
using ExpressThat.LovelyGit.Services.Git.Cli;
using LovelyGit.Tests.Git.WorkingTree;

namespace LovelyGit.Tests.Git.Bisect;

public sealed class GitBisectReviewTests
{
    private static readonly RepositoryTemplate<IReadOnlyList<string>> History = new(
        "lovelygit-bisect-candidates-",
        directory =>
        {
            var root = directory.FullName;
            var initial = InitializedRepositoryTemplate.CopyInto(directory);
            var commits = GitFastImportFixtureSeeder.SeedLinearFileHistoryAsync(
                root, "refs/heads/main", initial, "behavior.txt", ["first", "second", "third", "last"])
                .GetAwaiter().GetResult();
            new GitCliService().ExecuteBufferedAsync(["reset", "--hard", "main"], root).GetAwaiter().GetResult();
            return commits;
        });

    [Fact]
    public async Task NoCheckoutUsesGitsActualCandidateAndLeavesTheBranchAndFilesUntouched()
    {
        using var folder = TemporaryDirectory.Create("lovelygit-bisect-no-checkout-");
        var root = folder.Path;
        var commits = History.CopyInto(new DirectoryInfo(root));
        var git = new GitCliService();
        await git.ExecuteBufferedAsync(["bisect", "start", "--no-checkout", commits[^1], commits[0]], root);
        var candidate = (await GitTestProcess.RunAsync(root, "rev-parse", "BISECT_HEAD")).Trim();
        Assert.NotEqual(commits[^1], candidate);
        var reader = new NativeGitBisectStateReader();
        var state = await reader.ReadAsync(root, CancellationToken.None);

        Assert.True(state.IsActive);
        Assert.Equal(candidate, state.CurrentCommit);
        Assert.True(state.IsNoCheckout);
        Assert.Null(state.RevisionError);
        Assert.NotNull(state.StateId);
        var service = new GitBisectCommandService(new GitOperationService(git), reader);
        var next = await service.ExecuteAsync(
            TestCheckout.At(root), GitBisectAction.MarkGood, null, CancellationToken.None, state.StateId);
        Assert.Contains(candidate, next.GoodCommits);
        Assert.DoesNotContain(commits[^1], next.GoodCommits);
        Assert.NotEqual(state.StateId, next.StateId);
        var reset = await service.ExecuteAsync(
            TestCheckout.At(root), GitBisectAction.Reset, null, CancellationToken.None, next.StateId);
        Assert.False(reset.IsActive);
        Assert.Equal("last", File.ReadAllText(Path.Combine(root, "behavior.txt")));
        Assert.Equal("ref: refs/heads/main", File.ReadAllText(Path.Combine(root, ".git", "HEAD")).Trim());
    }

    [Fact]
    public async Task MissingCandidateKeepsTheActiveSessionVisible()
    {
        using var folder = TemporaryDirectory.Create("lovelygit-bisect-missing-");
        var root = folder.Path;
        InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(root));
        var git = Path.Combine(root, ".git");
        File.WriteAllText(Path.Combine(git, "BISECT_START"), "main\n");
        var unavailable = new string('a', 40);
        File.WriteAllText(Path.Combine(git, "HEAD"), unavailable + "\n");

        var state = await new NativeGitBisectStateReader().ReadAsync(root, CancellationToken.None);

        Assert.True(state.IsActive);
        Assert.Equal(unavailable, state.CurrentCommit);
        Assert.Null(state.CurrentSubject);
        Assert.Contains("unreadable", state.RevisionError);
        Assert.Equal("main", state.StartingReference);
    }

    [Theory]
    [InlineData(GitBisectAction.MarkGood)]
    [InlineData(GitBisectAction.MarkBad)]
    [InlineData(GitBisectAction.Skip)]
    [InlineData(GitBisectAction.Reset)]
    public async Task ChangedOrUnreviewedSessionCannotAdvanceOrReset(GitBisectAction action)
    {
        using var folder = TemporaryDirectory.Create("lovelygit-bisect-stale-");
        var root = folder.Path;
        var commits = History.CopyInto(new DirectoryInfo(root));
        var git = Path.Combine(root, ".git");
        File.WriteAllText(Path.Combine(git, "BISECT_START"), "main\n");
        var candidate = Path.Combine(git, "BISECT_HEAD");
        File.WriteAllText(candidate, commits[1]);
        var reader = new NativeGitBisectStateReader();
        var state = await reader.ReadAsync(root, CancellationToken.None);
        Assert.Equal(commits[1], state.CurrentCommit);
        var service = new GitBisectCommandService(new GitOperationService(new GitCliService()), reader);
        File.WriteAllText(candidate, commits[2]);

        foreach (var expected in new[] { null, state.StateId })
        {
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                service.ExecuteAsync(TestCheckout.At(root), action, null, CancellationToken.None, expected));
            Assert.Contains("session changed", error.Message);
            Assert.Equal(commits[2], File.ReadAllText(candidate));
            Assert.Equal("main\n", File.ReadAllText(Path.Combine(git, "BISECT_START")));
            Assert.False(File.Exists(Path.Combine(git, "BISECT_LOG")));
            Assert.Equal("last", File.ReadAllText(Path.Combine(root, "behavior.txt")));
        }
    }

    [Fact]
    public async Task BrokenNoCheckoutCandidateCannotUseTheCheckedOutHead()
    {
        using var folder = TemporaryDirectory.Create("lovelygit-bisect-invalid-");
        var root = folder.Path;
        var commits = History.CopyInto(new DirectoryInfo(root));
        var git = Path.Combine(root, ".git");
        File.WriteAllText(Path.Combine(git, "BISECT_START"), "main\n");
        var marker = Path.Combine(git, "BISECT_HEAD");
        File.WriteAllText(marker, "broken");
        var reader = new NativeGitBisectStateReader();
        var state = await reader.ReadAsync(root, CancellationToken.None);
        Assert.True(state.IsNoCheckout);
        Assert.Null(state.CurrentCommit);
        var service = new GitBisectCommandService(new GitOperationService(new GitCliService()), reader);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ExecuteAsync(TestCheckout.At(root), GitBisectAction.MarkGood, null, CancellationToken.None, state.StateId));
        Assert.Contains("unreadable", error.Message);
        Assert.Equal("broken", File.ReadAllText(marker));
        Assert.False(File.Exists(Path.Combine(git, "BISECT_LOG")));

        File.WriteAllText(marker, commits[1]);
        var recovered = await reader.ReadAsync(root, CancellationToken.None);
        Assert.Null(recovered.RevisionError);
        Assert.Equal(commits[1], recovered.CurrentCommit);
        Assert.NotNull(recovered.CurrentSubject);
    }

    [Fact]
    public async Task ChangedLogInvalidatesReviewEvenWithTheSameTimestampAndCandidate()
    {
        using var folder = TemporaryDirectory.Create("lovelygit-bisect-log-");
        var root = folder.Path;
        var commits = History.CopyInto(new DirectoryInfo(root));
        var git = Path.Combine(root, ".git");
        File.WriteAllText(Path.Combine(git, "BISECT_START"), "main\n");
        var log = Path.Combine(git, "BISECT_LOG");
        File.WriteAllText(log, $"git bisect skip {commits[0]}\n");
        var timestamp = File.GetLastWriteTimeUtc(log);
        var reader = new NativeGitBisectStateReader();
        var state = await reader.ReadAsync(root, CancellationToken.None);
        var service = new GitBisectCommandService(new GitOperationService(new GitCliService()), reader);
        File.WriteAllText(log, $"git bisect skip {commits[1]}\n");
        File.SetLastWriteTimeUtc(log, timestamp);

        var next = await reader.ReadAsync(root, CancellationToken.None);
        Assert.NotEqual(state.StateId, next.StateId);
        Assert.Equal(state.CurrentCommit, next.CurrentCommit);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ExecuteAsync(TestCheckout.At(root), GitBisectAction.Reset, null, CancellationToken.None, state.StateId));
        Assert.Contains("session changed", error.Message);
        Assert.Equal($"git bisect skip {commits[1]}\n", File.ReadAllText(log));

        File.AppendAllText(log, $"# first bad commit: [{commits[2]}] culprit");
        var result = await reader.ReadAsync(root, CancellationToken.None);
        var finished = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ExecuteAsync(TestCheckout.At(root), GitBisectAction.Skip, null, CancellationToken.None, result.StateId));
        Assert.Contains("already found", finished.Message);
        Assert.Equal(result.StateId, (await reader.ReadAsync(root, CancellationToken.None)).StateId);
    }
}
