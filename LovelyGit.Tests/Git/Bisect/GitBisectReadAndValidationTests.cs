using ExpressThat.LovelyGit.Services.Git.Bisect;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using LovelyGit.Tests.Git.WorkingTree;

namespace LovelyGit.Tests.Git.Bisect;

public sealed class GitBisectReadAndValidationTests
{
    [Fact]
    public async Task Start_RejectsUnknownGoodCommitWithoutChangingRepository()
    {
        using var repository = BisectRepository.Create();
        var reader = new NativeGitBisectStateReader();

        await Assert.ThrowsAsync<ArgumentException>(() => CreateService(reader).ExecuteAsync(
            TestCheckout.At(repository.Path),
            GitBisectAction.Start,
            "0".PadLeft(40, '0'),
            CancellationToken.None));

        Assert.False((await reader.ReadAsync(repository.Path, CancellationToken.None)).IsActive);
    }

    [Fact]
    public async Task Start_InvalidTargetsAndCancellationLeaveRepositoryUnchanged()
    {
        using var repository = BisectRepository.Create();
        var reader = new NativeGitBisectStateReader();
        var service = CreateService(reader);
        var head = repository.Commits[^1];
        var entries = await new GitIndexReader().ReadEntriesForPathAsync(
            Path.Combine(repository.Path, ".git"), GitObjectFormat.Sha1, "behavior.txt", CancellationToken.None);
        var blob = Assert.Single(entries).ObjectId.Value;

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.ExecuteAsync(
            TestCheckout.At(repository.Path), GitBisectAction.Start, head, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(() => service.ExecuteAsync(
            TestCheckout.At(repository.Path), GitBisectAction.Start, blob, CancellationToken.None));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.ExecuteAsync(
            TestCheckout.At(repository.Path), GitBisectAction.Start, repository.Commits[0], cancellation.Token));

        Assert.False((await reader.ReadAsync(repository.Path, CancellationToken.None)).IsActive);
        repository.AssertOnMain();
    }

    [Theory]
    [InlineData("bad")]
    [InlineData("'bad'")]
    public async Task Reader_UsesOnlyConfirmedResultsWithValidObjectIds(string term)
    {
        using var repository = BisectRepository.Create();
        var git = Path.Combine(repository.Path, ".git");
        var bad = repository.Commits[2];
        SeedBisectRefs(git, bad, repository.Commits[0]);
        var log = Path.Combine(git, "BISECT_LOG");
        var reader = new NativeGitBisectStateReader();
        var noise = $"# possible first {term} commit: [{bad}] ambiguous\n" +
            $"# first {term} commit: [invalid] broken\n" +
            $"# first {term} commit: [{bad}\n";
        await File.WriteAllTextAsync(log, noise);
        Assert.Null((await reader.ReadAsync(repository.Path, CancellationToken.None)).FirstBadCommit);

        await File.AppendAllTextAsync(log, $"# first {term} commit: [{bad}] confirmed\n" + noise);
        var state = await reader.ReadAsync(repository.Path, CancellationToken.None);
        Assert.Equal(bad, state.FirstBadCommit);
        Assert.Equal(bad, state.BadCommit);
    }

    [Fact]
    public async Task Reader_UsesLinkedWorktreeBisectRefsInsteadOfCommonRefs()
    {
        using var repository = BisectRepository.Create();
        var worktreePath = Path.Combine(Path.GetTempPath(), $"lovelygit-bisect-linked-{Guid.NewGuid():N}");
        try
        {
            await GitTestProcess.RunAsync(
                repository.Path, "worktree", "add", "-b", "linked-bisect", worktreePath, "main");
            var paths = await GitRepositoryDiscovery.ResolveRepositoryPathsAsync(
                worktreePath, CancellationToken.None);
            SeedBisectRefs(paths.WorktreeGitDirectory, repository.Commits[1], repository.Commits[0]);
            var commonRefs = Directory.CreateDirectory(
                Path.Combine(paths.GitDirectory, "refs", "bisect"));
            await File.WriteAllTextAsync(
                Path.Combine(commonRefs.FullName, "bad"), repository.Commits[^1] + "\n");

            var state = await new NativeGitBisectStateReader().ReadAsync(
                worktreePath, CancellationToken.None);

            Assert.True(state.IsActive);
            Assert.Equal(repository.Commits[1], state.BadCommit);
            Assert.Equal([repository.Commits[0]], state.GoodCommits);
            var startPath = Path.Combine(paths.WorktreeGitDirectory, "BISECT_START");
            var startBefore = await File.ReadAllBytesAsync(startPath);
            using var cancellation = new CancellationTokenSource();
            cancellation.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                new NativeGitBisectStateReader().ReadAsync(worktreePath, cancellation.Token));
            Assert.Equal(startBefore, await File.ReadAllBytesAsync(startPath));
        }
        finally
        {
            await GitTestProcess.RunAsync(repository.Path, "worktree", "remove", "--force", worktreePath);
            if (Directory.Exists(worktreePath)) Directory.Delete(worktreePath, recursive: true);
        }
    }

    private static void SeedBisectRefs(string gitDirectory, string bad, string good)
    {
        var refs = Directory.CreateDirectory(Path.Combine(gitDirectory, "refs", "bisect"));
        File.WriteAllText(Path.Combine(refs.FullName, "bad"), bad + "\n");
        File.WriteAllText(Path.Combine(refs.FullName, $"good-{good}"), good + "\n");
        File.WriteAllText(Path.Combine(refs.FullName, "good-malformed"), "not-an-object-id\n");
        File.WriteAllText(Path.Combine(gitDirectory, "BISECT_START"), "linked-bisect\n");
    }

    private static GitBisectCommandService CreateService(NativeGitBisectStateReader reader) =>
        new(new GitOperationService(new GitCliService()), reader);
}
