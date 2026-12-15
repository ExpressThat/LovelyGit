using ExpressThat.LovelyGit.Services.Git.Checkout;
using ExpressThat.LovelyGit.Services.Git.Cli;

namespace LovelyGit.Tests.Git.Branches;

public sealed class GitCheckoutCommitCommandServiceTests
{
    [Fact]
    public async Task CheckoutCommitAsync_DetachesHeadAtExactCommit()
    {
        using var repository = TemporaryGitRepository.Create();
        var service = new GitCheckoutCommandService(repository.GitCliService);

        await service.CheckoutCommitDetachedAsync(
            TestCheckout.At(repository.Path),
            repository.HeadCommitHash,
            CancellationToken.None);

        Assert.Equal(repository.HeadCommitHash, File.ReadAllText(Path.Combine(repository.Path, ".git", "HEAD")).Trim());
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-a-hash")]
    [InlineData("0123456")]
    public async Task CheckoutCommitAsync_RejectsInvalidHashWithoutMovingHead(string hash)
    {
        var directory = Directory.CreateTempSubdirectory("lovelygit-invalid-checkout-commit-");
        var sentinel = Path.Combine(directory.FullName, "sentinel.txt");
        await File.WriteAllTextAsync(sentinel, "unchanged");

        try
        {
            await Assert.ThrowsAsync<ArgumentException>(() =>
                new GitCheckoutCommandService(new GitCliService()).CheckoutCommitDetachedAsync(
                    TestCheckout.At(directory.FullName),
                    hash,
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
    public async Task CheckoutCommitAsync_ConflictingChangesPreserveBranchAndWorktree()
    {
        using var repository = TemporaryGitRepository.Create();
        var service = new GitCheckoutCommandService(repository.GitCliService);
        await File.WriteAllTextAsync(Path.Combine(repository.Path, "tracked.txt"), "committed");
        await RunAsync(repository, "add", "tracked.txt");
        await RunAsync(repository, "commit", "-m", "Tracked file");
        var branchHead = repository.ReadDefaultBranchHead();
        await File.WriteAllTextAsync(Path.Combine(repository.Path, "tracked.txt"), "local change");

        var error = await Assert.ThrowsAsync<GitOperationException>(() =>
            service.CheckoutCommitDetachedAsync(
                TestCheckout.At(repository.Path),
                repository.HeadCommitHash,
                CancellationToken.None));

        Assert.Contains("local changes", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(branchHead, repository.ReadDefaultBranchHead());
        Assert.Equal("local change", await File.ReadAllTextAsync(
            Path.Combine(repository.Path, "tracked.txt")));
    }

    [Fact]
    public async Task CheckoutCommitAsync_CancellationDoesNotMoveHead()
    {
        var missingPath = Path.Combine(Path.GetTempPath(), $"lovelygit-cancelled-{Guid.NewGuid():N}");
        var service = new GitCheckoutCommandService(new GitCliService());
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            service.CheckoutCommitDetachedAsync(
                TestCheckout.At(missingPath),
                new string('0', 40),
                cancellation.Token));

        Assert.False(Directory.Exists(missingPath));
    }

    [Fact]
    public async Task CheckoutCommitAsync_MissingCommitDoesNotMoveHead()
    {
        using var repository = TemporaryGitRepository.Create();
        var head = repository.ReadDefaultBranchHead();

        await Assert.ThrowsAsync<ArgumentException>(() =>
            new GitCheckoutCommandService(repository.GitCliService).CheckoutCommitDetachedAsync(
                TestCheckout.At(repository.Path), new string('f', 40), CancellationToken.None));

        Assert.Equal(head, repository.ReadDefaultBranchHead());
    }

    [Fact]
    public async Task CheckoutCommitAsync_NonCommitObjectDoesNotMoveHead()
    {
        using var repository = TemporaryGitRepository.Create();
        var head = repository.ReadDefaultBranchHead();
        var blobPath = Path.Combine(repository.Path, "blob.txt");
        await File.WriteAllTextAsync(blobPath, "not a commit");
        var blob = await OutputAsync(repository, "hash-object", "-w", "--", blobPath);

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            new GitCheckoutCommandService(repository.GitCliService).CheckoutCommitDetachedAsync(
                TestCheckout.At(repository.Path), blob, CancellationToken.None));

        Assert.Equal(head, repository.ReadDefaultBranchHead());
    }

    private static async Task RunAsync(
        TemporaryGitRepository repository,
        params string[] arguments) =>
        await repository.GitCliService.ExecuteBufferedAsync(arguments, repository.Path);

    private static async Task<string> OutputAsync(
        TemporaryGitRepository repository,
        params string[] arguments) =>
        (await repository.GitCliService.ExecuteBufferedAsync(arguments, repository.Path))
        .StandardOutput.Trim();
}
