using ExpressThat.LovelyGit.Services.Git.Branches;
using ExpressThat.LovelyGit.Services.Git.Cli;
using LovelyGit.Tests.Git.Cli;

namespace LovelyGit.Tests.Git.Branches;

public sealed class GitBranchRemoteCommandServiceTests
{
    [Fact]
    public async Task PullBranchAsync_PullsOriginBranchIntoCurrentBranch()
    {
        using var repository = TemporaryRemoteGitRepository.Create();
        var branchService = new GitBranchCommandService(repository.GitCliService);
        var localPath = repository.ClonePath;
        repository.CommitAndPushFromUpdater("remote.txt", "remote change");

        await branchService.PullBranchAsync(
            TestCheckout.At(localPath),
            "master",
            CancellationToken.None);

        Assert.Equal(repository.Head(repository.BarePath), repository.Head(localPath));
    }

    [Fact]
    public async Task SetAndUnsetBranchUpstreamAsync_UpdatesBranchTracking()
    {
        using var repository = TemporaryRemoteGitRepository.Create();
        var branchService = new GitBranchCommandService(repository.GitCliService);
        const string branchName = "master";
        const string upstreamName = "origin/master";

        await branchService.SetBranchUpstreamAsync(
            TestCheckout.At(repository.ClonePath),
            branchName,
            upstreamName,
            CancellationToken.None);

        var nativeUpstream = Assert.Single(
            await GitBranchUpstreamConfigReader.ReadAsync(
                Path.Combine(repository.ClonePath, ".git"),
                CancellationToken.None));

        await branchService.UnsetBranchUpstreamAsync(
            TestCheckout.At(repository.ClonePath),
            branchName,
            CancellationToken.None);

        Assert.Equal(branchName, nativeUpstream.BranchName);
        Assert.Equal(upstreamName, nativeUpstream.UpstreamName);
        Assert.Empty(
            await GitBranchUpstreamConfigReader.ReadAsync(
                Path.Combine(repository.ClonePath, ".git"),
                CancellationToken.None));
    }

    [Fact]
    public async Task DeleteRemoteBranchAsync_RemovesOnlyTheRemoteBranch()
    {
        using var repository = TemporaryRemoteGitRepository.Create();
        var service = new GitBranchCommandService(repository.GitCliService);
        repository.RunGit(repository.ClonePath, ["switch", "-c", "feature/remove"]);
        repository.RunGit(repository.ClonePath, ["push", "origin", "feature/remove"]);
        repository.RunGit(repository.ClonePath, ["switch", "master"]);

        await service.DeleteRemoteBranchAsync(
            TestCheckout.At(repository.ClonePath),
            "origin/feature/remove",
            CancellationToken.None);

        Assert.False(repository.HasRef(repository.BarePath, "refs/heads/feature/remove"));
        Assert.True(repository.HasRef(repository.ClonePath, "refs/heads/feature/remove"));
        Assert.False(repository.HasRef(
            repository.ClonePath,
            "refs/remotes/origin/feature/remove"));
    }

    [Theory]
    [InlineData("origin")]
    [InlineData("bad remote/feature")]
    [InlineData("origin/../feature")]
    public async Task DeleteRemoteBranchAsync_RejectsInvalidNamesWithoutMutation(
        string remoteBranchName)
    {
        var missingPath = Path.Combine(Path.GetTempPath(), $"lovelygit-invalid-{Guid.NewGuid():N}");
        var service = new GitBranchCommandService(new GitCliService());

        await Assert.ThrowsAsync<ArgumentException>(() => service.DeleteRemoteBranchAsync(
            TestCheckout.At(missingPath),
            remoteBranchName,
            CancellationToken.None));

        Assert.False(Directory.Exists(missingPath));
    }

}
