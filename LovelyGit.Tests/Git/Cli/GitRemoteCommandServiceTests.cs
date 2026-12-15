using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.WorkingTree;

namespace LovelyGit.Tests.Git.Cli;

[Collection(GitShellIntegrationCollection.Name)]
public sealed class GitRemoteCommandServiceTests
{
    [Fact]
    public async Task FetchAsync_AllWithPrune_UpdatesEveryRemoteAndRemovesDeletedRefs()
    {
        using var repository = TemporaryRemoteGitRepository.CreateForRefTransfers();
        var service = new GitRemoteCommandService(repository.GitCliService);
        var backupPath = repository.CreateBareRemoteCopy("backup", "backup-only");
        repository.AddRemoteConfig("backup", backupPath);
        repository.WriteRemoteTrackingRef("origin", "obsolete");

        await service.FetchAsync(
            TestCheckout.At(repository.ClonePath),
            remoteName: null,
            prune: true,
            CancellationToken.None);

        Assert.True(repository.HasRef(
            repository.ClonePath, "refs/remotes/backup/backup-only"));
        Assert.False(repository.HasRef(
            repository.ClonePath, "refs/remotes/origin/obsolete"));
    }

    [Fact]
    public async Task PullAsync_Rebase_ReplaysLocalCommitOnRemoteHead()
    {
        using var repository = TemporaryRemoteGitRepository.CreateDiverged();
        var service = new GitRemoteCommandService(repository.GitCliService);

        await service.PullAsync(
            TestCheckout.At(repository.ClonePath),
            GitPullMode.Rebase,
            remoteName: null,
            CancellationToken.None);

        var subjects = repository.RunGit(
                repository.ClonePath,
                ["log", "--format=%s", "-2"])
            .StandardOutput
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);

        Assert.Equal("local change", subjects[0]);
        Assert.Equal("remote change", subjects[1]);
    }

    [Fact]
    public async Task PullAsync_FastForwardOnly_RejectsDivergedBranches()
    {
        using var repository = TemporaryRemoteGitRepository.CreateDiverged();
        var service = new GitRemoteCommandService(repository.GitCliService);
        var localHead = repository.Head(repository.ClonePath);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.PullAsync(
                TestCheckout.At(repository.ClonePath),
                GitPullMode.FastForwardOnly,
                remoteName: null,
                CancellationToken.None));
        Assert.Equal(localHead, repository.Head(repository.ClonePath));
        Assert.Empty(repository.RunGit(repository.ClonePath, ["status", "--porcelain"]).StandardOutput);
    }

    [Fact]
    public async Task PushAsync_ForceWithLease_ReplacesHistoryOnlyAfterNormalPushRejectsIt()
    {
        using var repository = TemporaryRemoteGitRepository.Create();
        var service = new GitRemoteCommandService(repository.GitCliService);
        repository.Commit(repository.ClonePath, "first.txt", "first local change");
        await service.PushAsync(
            TestCheckout.At(repository.ClonePath),
            GitPushMode.Normal,
            remoteName: null,
            CancellationToken.None);
        repository.RunGit(repository.ClonePath, ["reset", "--hard", "HEAD~1"]);
        repository.Commit(repository.ClonePath, "replacement.txt", "replacement history");

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.PushAsync(
            TestCheckout.At(repository.ClonePath),
            GitPushMode.Normal,
            remoteName: null,
            CancellationToken.None));
        await service.PushAsync(
            TestCheckout.At(repository.ClonePath),
            GitPushMode.ForceWithLease,
            remoteName: null,
            CancellationToken.None);

        Assert.Equal(repository.Head(repository.ClonePath), repository.Head(repository.BarePath));
    }

    [Fact]
    public async Task PushAsync_ForceWithLease_RejectsRemoteWorkNotSeenLocally()
    {
        using var repository = TemporaryRemoteGitRepository.CreateDiverged();
        var service = new GitRemoteCommandService(repository.GitCliService);
        var remoteHead = repository.Head(repository.BarePath);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => service.PushAsync(
            TestCheckout.At(repository.ClonePath),
            GitPushMode.ForceWithLease,
            remoteName: null,
            CancellationToken.None));

        Assert.Contains("rejected", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(remoteHead, repository.Head(repository.BarePath));
    }
}
