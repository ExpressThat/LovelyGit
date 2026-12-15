using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.Reset;
using ExpressThat.LovelyGit.Services.Git.WorkingTree.Models;

namespace LovelyGit.Tests.Git.Reset;

public sealed partial class GitResetCommandServiceTests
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
            TestCheckout.At(repository.Path),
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
                TestCheckout.At(repository.Path),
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
                    TestCheckout.At(directory.FullName),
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
                TestCheckout.At(repository.Path),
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
                TestCheckout.At(repository.Path),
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
                TestCheckout.At(missingPath),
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

        var resolve = TestCheckout.At(repository.Path);
        var paths = await resolve(default);
        await Assert.ThrowsAsync<GitOperationException>(() =>
            repository.Service.UndoLastCommitAsync(
                resolve,
                paths,
                repository.FirstCommitHash,
                repository.FirstCommitHash,
                "refs/heads/main", CancellationToken.None));

        Assert.Equal(repository.SecondCommitHash, repository.HeadHash);
        Assert.Equal(index, File.ReadAllBytes(Path.Combine(repository.Path, ".git", "index")));
        Assert.Equal("after", File.ReadAllText(Path.Combine(repository.Path, "file.txt")));
    }
}
