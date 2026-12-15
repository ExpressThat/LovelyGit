using ExpressThat.LovelyGit.Services.Git.Bisect;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using LovelyGit.Tests.Git.WorkingTree;

namespace LovelyGit.Tests.Git.Bisect;

[Collection(GitShellIntegrationCollection.Name)]
public sealed class GitBisectServicesTests
{
    [Fact]
    public async Task BisectWorkflow_FindsFirstBadCommitAndRestoresStartingBranch()
    {
        using var repository = CreateRepository();
        var commits = repository.Commits;
        var reader = new NativeGitBisectStateReader();
        var service = CreateService(reader);

        var state = await service.ExecuteAsync(
            repository.Path,
            GitBisectAction.Start,
            commits[0],
            CancellationToken.None);
        Assert.True(state.IsActive);
        Assert.Equal("main", state.StartingReference);

        for (var step = 0; step < 8 && state.FirstBadCommit == null; step++)
        {
            var currentIndex = commits.IndexOf(state.CurrentCommit!);
            Assert.True(currentIndex >= 0, $"Unexpected bisect commit {state.CurrentCommit}");
            state = await service.ExecuteAsync(
                repository.Path,
                currentIndex >= 2 ? GitBisectAction.MarkBad : GitBisectAction.MarkGood,
                goodCommit: null,
                CancellationToken.None, state.StateId);
        }

        Assert.Equal(commits[2], state.FirstBadCommit);
        Assert.Equal(commits[2], state.BadCommit);
        var reset = await service.ExecuteAsync(
            repository.Path,
            GitBisectAction.Reset,
            goodCommit: null,
            CancellationToken.None, state.StateId);
        Assert.False(reset.IsActive);
        AssertOnMain(repository);
    }

    [Fact]
    public async Task Start_RejectsUnknownGoodCommitWithoutChangingRepository()
    {
        using var repository = CreateRepository();
        var reader = new NativeGitBisectStateReader();

        await Assert.ThrowsAsync<ArgumentException>(() => CreateService(reader).ExecuteAsync(
            repository.Path,
            GitBisectAction.Start,
            "0".PadLeft(40, '0'),
            CancellationToken.None));

        Assert.False((await reader.ReadAsync(repository.Path, CancellationToken.None)).IsActive);
    }

    [Fact]
    public async Task Start_InvalidTargetsAndCancellationLeaveRepositoryUnchanged()
    {
        using var repository = CreateRepository();
        var reader = new NativeGitBisectStateReader();
        var service = CreateService(reader);
        var head = repository.Commits[^1];
        var entries = await new GitIndexReader().ReadEntriesForPathAsync(
            Path.Combine(repository.Path, ".git"), GitObjectFormat.Sha1, "behavior.txt", CancellationToken.None);
        var blob = Assert.Single(entries).ObjectId.Value;

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.ExecuteAsync(
            repository.Path, GitBisectAction.Start, head, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(() => service.ExecuteAsync(
            repository.Path, GitBisectAction.Start, blob, CancellationToken.None));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.ExecuteAsync(
            repository.Path, GitBisectAction.Start, repository.Commits[0], cancellation.Token));

        Assert.False((await reader.ReadAsync(repository.Path, CancellationToken.None)).IsActive);
        AssertOnMain(repository);
    }

    private static void AssertOnMain(BisectRepository repository)
    {
        var git = Path.Combine(repository.Path, ".git");
        Assert.Equal("ref: refs/heads/main", File.ReadAllText(Path.Combine(git, "HEAD")).Trim());
        Assert.Equal(repository.Commits[^1], File.ReadAllText(Path.Combine(git, "refs", "heads", "main")).Trim());
    }

    [Fact]
    public async Task Skip_MovesToAnotherCandidateWithoutEndingSession()
    {
        using var repository = CreateRepository();
        var commits = repository.Commits;
        var reader = new NativeGitBisectStateReader();
        var service = CreateService(reader);
        var started = await service.ExecuteAsync(
            repository.Path,
            GitBisectAction.Start,
            commits[0],
            CancellationToken.None);

        var skipped = await service.ExecuteAsync(
            repository.Path,
            GitBisectAction.Skip,
            goodCommit: null,
            CancellationToken.None, started.StateId);

        Assert.True(skipped.IsActive);
        Assert.NotEqual(started.CurrentCommit, skipped.CurrentCommit);
        await service.ExecuteAsync(
            repository.Path,
            GitBisectAction.Reset,
            goodCommit: null,
            CancellationToken.None, skipped.StateId);
    }

    [Theory]
    [InlineData("bad")]
    [InlineData("'bad'")]
    public async Task Reader_UsesOnlyConfirmedResultsWithValidObjectIds(string term)
    {
        using var repository = CreateRepository();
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
        using var repository = CreateRepository();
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

    private static BisectRepository CreateRepository() => BisectRepository.Create();

    private static async Task<List<string>> CreateHistoryAsync(string repositoryPath)
    {
        var baseHash = InitializedRepositoryTemplate.CopyInto(
            new DirectoryInfo(repositoryPath));
        var contents = Enumerable.Range(0, 5)
            .Select(index => $"{(index < 2 ? "good" : "bad")} revision {index}\n")
            .ToArray();
        var commits = await GitFastImportFixtureSeeder.SeedLinearFileHistoryAsync(
            repositoryPath, "refs/heads/main", baseHash, "behavior.txt", contents);
        await GitTestProcess.RunAsync(repositoryPath, "reset", "--hard", "main");
        return commits.ToList();
    }

    private sealed class BisectRepository : IDisposable
    {
        private static readonly RepositoryTemplate<List<string>> Template = new(
            "lovelygit-bisect-template-",
            directory => CreateHistoryAsync(directory.FullName).GetAwaiter().GetResult());
        private readonly DirectoryInfo _directory;

        private BisectRepository(DirectoryInfo directory, List<string> commits)
        {
            _directory = directory;
            Commits = commits;
        }

        public List<string> Commits { get; }
        public string Path => _directory.FullName;

        public static BisectRepository Create()
        {
            var (directory, commits) = Template.CreateCopy("lovelygit-bisect-");
            return new BisectRepository(directory, commits);
        }

        public void Dispose()
        {
            foreach (var file in _directory.EnumerateFiles("*", SearchOption.AllDirectories))
                file.Attributes = FileAttributes.Normal;
            _directory.Delete(recursive: true);
        }
    }
}
