using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.Reset;
using ExpressThat.LovelyGit.Services.Git.WorkingTree.Models;

namespace LovelyGit.Tests.Git.Reset;

public sealed class GitResetCommandServiceTests
{
    [Theory]
    [InlineData(GitResetMode.Soft, "--soft", false)]
    [InlineData(GitResetMode.Mixed, "--mixed", true)]
    [InlineData(GitResetMode.Hard, "--hard", false)]
    public void BuildResetArguments_SkipsOnlyTheDuplicateMixedRefresh(
        GitResetMode mode,
        string modeArgument,
        bool expectNoRefresh)
    {
        const string commitHash = "0123456789012345678901234567890123456789";
        var arguments = GitResetCommandService.BuildResetArguments(
            mode,
            commitHash);

        var expected = expectNoRefresh
            ? new[] { "reset", modeArgument, "--no-refresh", commitHash }
            : ["reset", modeArgument, commitHash];
        Assert.Equal(expected, arguments);
    }

    [Theory]
    [InlineData(GitResetMode.Soft, true, false, "after")]
    [InlineData(GitResetMode.Mixed, false, true, "after")]
    [InlineData(GitResetMode.Hard, false, false, "before")]
    public async Task ResetCurrentBranchToCommitAsync_PreservesExpectedState(
        GitResetMode mode,
        bool expectStagedChange,
        bool expectWorkingChange,
        string expectedContent)
    {
        using var repository = TemporaryGitRepository.Create();

        await repository.Service.ResetCurrentBranchToCommitAsync(
            repository.Path,
            repository.FirstCommitHash,
            mode,
            CancellationToken.None);

        Assert.Equal(repository.FirstCommitHash, repository.HeadHash);
        Assert.Equal(expectStagedChange, repository.RunGit(["diff", "--cached", "--name-only"]) != string.Empty);
        Assert.Equal(expectWorkingChange, repository.RunGit(["diff", "--name-only"]) != string.Empty);
        Assert.Equal(expectedContent, File.ReadAllText(Path.Combine(repository.Path, "file.txt")));
    }

    [Fact]
    public async Task ResetCurrentBranchToCommitAsync_RejectsDetachedHead()
    {
        using var repository = TemporaryGitRepository.Create();
        repository.RunGit(["switch", "--detach", repository.SecondCommitHash]);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            repository.Service.ResetCurrentBranchToCommitAsync(
                repository.Path,
                repository.FirstCommitHash,
                GitResetMode.Mixed,
                CancellationToken.None));

        Assert.Contains("local branch", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(repository.SecondCommitHash, repository.HeadHash);
    }

    [Fact]
    public async Task ResetCurrentBranchToCommitAsync_RejectsInvalidHashWithoutMutation()
    {
        var directory = Directory.CreateTempSubdirectory("lovelygit-invalid-reset-");
        var sentinel = Path.Combine(directory.FullName, "sentinel.txt");
        await File.WriteAllTextAsync(sentinel, "unchanged");

        try
        {
            var service = new GitResetCommandService(
                new GitOperationService(new GitCliService()));
            await Assert.ThrowsAsync<ArgumentException>(() =>
                service.ResetCurrentBranchToCommitAsync(
                    directory.FullName,
                    "not-a-hash",
                    GitResetMode.Mixed,
                    CancellationToken.None));

            Assert.Equal("unchanged", await File.ReadAllTextAsync(sentinel));
            Assert.False(Directory.Exists(Path.Combine(directory.FullName, ".git")));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task ResetCurrentBranchToCommitAsync_RejectsActiveRepositoryOperation()
    {
        using var repository = TemporaryGitRepository.Create();
        var mergeHeadPath = Path.Combine(repository.Path, ".git", "MERGE_HEAD");
        File.WriteAllText(mergeHeadPath, repository.FirstCommitHash);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            repository.Service.ResetCurrentBranchToCommitAsync(
                repository.Path,
                repository.FirstCommitHash,
                GitResetMode.Hard,
                CancellationToken.None));

        Assert.Contains("active merge", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(repository.SecondCommitHash, repository.HeadHash);
    }

    [Fact]
    public async Task ResetCurrentBranchToCommitAsync_GitFailureLeavesRepositoryUnchanged()
    {
        using var repository = TemporaryGitRepository.Create();
        var index = File.ReadAllBytes(Path.Combine(repository.Path, ".git", "index"));

        await Assert.ThrowsAsync<GitOperationException>(() =>
            repository.Service.ResetCurrentBranchToCommitAsync(
                repository.Path,
                new string('f', 40),
                GitResetMode.Mixed,
                CancellationToken.None));

        Assert.Equal(repository.SecondCommitHash, repository.HeadHash);
        Assert.Equal(index, File.ReadAllBytes(Path.Combine(repository.Path, ".git", "index")));
        Assert.Equal("after", File.ReadAllText(Path.Combine(repository.Path, "file.txt")));
    }

    [Fact]
    public async Task ResetCurrentBranchToCommitAsync_PreCancellationLeavesRepositoryUnchanged()
    {
        var missingPath = Path.Combine(Path.GetTempPath(), $"lovelygit-cancelled-{Guid.NewGuid():N}");
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var service = new GitResetCommandService(new GitOperationService(new GitCliService()));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            service.ResetCurrentBranchToCommitAsync(
                missingPath,
                new string('0', 40),
                GitResetMode.Hard,
                cancellation.Token));

        Assert.False(Directory.Exists(missingPath));
    }

    [Fact]
    public async Task UndoLastCommitAsync_AtomicallyRejectsAnUnexpectedCurrentHead()
    {
        using var repository = TemporaryGitRepository.Create();
        var index = File.ReadAllBytes(Path.Combine(repository.Path, ".git", "index"));

        await Assert.ThrowsAsync<GitOperationException>(() =>
            repository.Service.UndoLastCommitAsync(
                repository.Path,
                repository.FirstCommitHash,
                repository.FirstCommitHash,
                CancellationToken.None));

        Assert.Equal(repository.SecondCommitHash, repository.HeadHash);
        Assert.Equal(index, File.ReadAllBytes(Path.Combine(repository.Path, ".git", "index")));
        Assert.Equal("after", File.ReadAllText(Path.Combine(repository.Path, "file.txt")));
    }

    private sealed class TemporaryGitRepository : IDisposable
    {
        private static readonly RepositoryTemplate<ResetHashes> Template = new(
            "lovelygit-reset-template-",
            InitializeTemplate);
        private readonly DirectoryInfo _directory;
        private readonly GitCliService _git;

        private TemporaryGitRepository(
            DirectoryInfo directory,
            GitCliService git,
            ResetHashes hashes)
        {
            _directory = directory;
            _git = git;
            Path = directory.FullName;
            FirstCommitHash = hashes.First;
            SecondCommitHash = hashes.Second;
            Service = new GitResetCommandService(new GitOperationService(git));
        }

        public string FirstCommitHash { get; }
        public string HeadHash => ReadHeadHash(Path);
        public string Path { get; }
        public GitResetCommandService Service { get; }
        public string SecondCommitHash { get; }

        public static TemporaryGitRepository Create()
        {
            var (directory, hashes) = Template.CreateCopy("lovelygit-reset-");
            var git = new GitCliService();
            return new TemporaryGitRepository(directory, git, hashes);
        }

        private static ResetHashes InitializeTemplate(DirectoryInfo directory)
        {
            var git = new GitCliService();
            InitializedRepositoryTemplate.CopyInto(directory);
            File.WriteAllText(System.IO.Path.Combine(directory.FullName, "file.txt"), "before");
            RunGit(git, directory.FullName, ["add", "file.txt"]);
            RunGit(git, directory.FullName, ["commit", "-m", "Before"]);
            var first = ReadHeadHash(directory.FullName);
            File.WriteAllText(System.IO.Path.Combine(directory.FullName, "file.txt"), "after");
            RunGit(git, directory.FullName, ["commit", "-am", "After"]);
            return new ResetHashes(first, ReadHeadHash(directory.FullName));
        }

        private static string ReadHeadHash(string repositoryPath)
        {
            var gitDirectory = System.IO.Path.Combine(repositoryPath, ".git");
            var head = File.ReadAllText(System.IO.Path.Combine(gitDirectory, "HEAD")).Trim();
            if (!head.StartsWith("ref:", StringComparison.Ordinal)) return head;
            var reference = head[4..].Trim().Replace('/', System.IO.Path.DirectorySeparatorChar);
            return File.ReadAllText(System.IO.Path.Combine(gitDirectory, reference)).Trim();
        }

        public void Dispose()
        {
            foreach (var file in _directory.EnumerateFiles("*", SearchOption.AllDirectories))
            {
                file.Attributes = FileAttributes.Normal;
            }

            _directory.Delete(recursive: true);
        }

        public string RunGit(IReadOnlyList<string> arguments)
        {
            var result = _git.ExecuteBufferedAsync(arguments, Path).GetAwaiter().GetResult();
            return result.ExitCode == 0 ? result.StandardOutput.Trim() : result.StandardError.Trim();
        }

        private static void RunGit(
            GitCliService git,
            string workingDirectory,
            IReadOnlyList<string> arguments) =>
            git.ExecuteBufferedAsync(arguments, workingDirectory).GetAwaiter().GetResult();
    }

    private readonly record struct ResetHashes(string First, string Second);
}
