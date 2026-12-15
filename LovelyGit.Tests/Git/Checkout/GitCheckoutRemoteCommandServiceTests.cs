using ExpressThat.LovelyGit.Services.Git.Branches;
using ExpressThat.LovelyGit.Services.Git.Checkout;
using ExpressThat.LovelyGit.Services.Git.Cli;
using LovelyGit.Tests.Git.Cli;

namespace LovelyGit.Tests.Git.Checkout;

public sealed class GitCheckoutRemoteCommandServiceTests
{
    [Fact]
    public async Task CheckoutRemoteBranchAsync_CreatesLocalTrackingBranch()
    {
        using var repository = TemporaryRemoteGitRepository.Create();
        SeedRemoteBranch(repository);
        var checkoutService = new GitCheckoutCommandService(repository.GitCliService);

        await checkoutService.CheckoutRemoteBranchAsync(
            TestCheckout.At(repository.ClonePath),
            "origin/feature/remote",
            "feature/local",
            CancellationToken.None);

        var head = File.ReadAllText(Path.Combine(repository.ClonePath, ".git", "HEAD")).Trim();
        var upstream = Assert.Single(
            await GitBranchUpstreamConfigReader.ReadAsync(
                Path.Combine(repository.ClonePath, ".git"),
                CancellationToken.None),
            item => item.BranchName == "feature/local");

        Assert.Equal("ref: refs/heads/feature/local", head);
        Assert.Equal("feature/local", upstream.BranchName);
        Assert.Equal("origin/feature/remote", upstream.UpstreamName);
    }

    [Fact]
    public async Task CheckoutRemoteBranchAsync_DuplicateLocalNameLeavesHeadUnchanged()
    {
        using var repository = TemporaryRemoteGitRepository.Create();
        SeedRemoteBranch(repository);
        var checkoutService = new GitCheckoutCommandService(repository.GitCliService);
        repository.RunGit(
            repository.ClonePath,
            ["switch", "--create", "existing-local", "--track", "origin/feature/remote"]);
        var originalHead = repository.Head(repository.ClonePath);

        await Assert.ThrowsAsync<GitOperationException>(() =>
            checkoutService.CheckoutRemoteBranchAsync(
                TestCheckout.At(repository.ClonePath),
                "origin/feature/remote",
                "existing-local",
                CancellationToken.None));

        Assert.Equal(originalHead, repository.Head(repository.ClonePath));
    }

    [Theory]
    [InlineData("origin")]
    [InlineData("bad remote/feature")]
    [InlineData("origin/../feature")]
    public async Task CheckoutRemoteBranchAsync_InvalidRemoteNameCreatesNoLocalBranch(
        string remoteBranchName)
    {
        var missingPath = Path.Combine(Path.GetTempPath(), $"lovelygit-invalid-{Guid.NewGuid():N}");
        var checkoutService = new GitCheckoutCommandService(new GitCliService());

        await Assert.ThrowsAsync<ArgumentException>(() =>
            checkoutService.CheckoutRemoteBranchAsync(
                TestCheckout.At(missingPath),
                remoteBranchName,
                "local-copy",
                CancellationToken.None));

        Assert.False(Directory.Exists(missingPath));
    }

    private static void SeedRemoteBranch(TemporaryRemoteGitRepository repository)
    {
        var hash = repository.Head(repository.ClonePath);
        RemoteRepositoryTemplate.WriteRef(
            repository.BarePath,
            "refs/heads/feature/remote",
            hash);
        repository.WriteRemoteTrackingRef("origin", "feature/remote");
    }
}
