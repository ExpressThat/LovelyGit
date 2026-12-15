using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.WorkingTree;

namespace LovelyGit.Tests.Git.Cli;

public sealed class GitRemoteConfigurationTests
{
    [Theory]
    [InlineData(false, "fetch", "--all")]
    [InlineData(true, "fetch", "--all", "--prune")]
    public void BuildFetchArguments_UsesEveryConfiguredRemote(
        bool prune,
        params string[] expected)
    {
        Assert.Equal(expected, GitRemoteCommandService.BuildFetchArguments(null, prune));
    }

    [Fact]
    public void BuildFetchArguments_TargetsOneValidatedRemoteWhenRequested()
    {
        Assert.Equal(
            ["fetch", "--prune", "upstream"],
            GitRemoteCommandService.BuildFetchArguments("upstream", prune: true));
    }

    [Fact]
    public void AddRemote_AppendsValidRemoteName()
    {
        var arguments = GitRemoteCommandService.AddRemote(["fetch"], "origin");

        Assert.Equal(["fetch", "origin"], arguments);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void AddRemote_LeavesArgumentsWithoutRemoteName(string? remoteName)
    {
        var arguments = GitRemoteCommandService.AddRemote(["pull", "--rebase"], remoteName);

        Assert.Equal(["pull", "--rebase"], arguments);
    }

    [Theory]
    [InlineData(" origin")]
    [InlineData("origin/main")]
    public void AddRemote_RejectsInvalidRemoteName(string remoteName)
    {
        Assert.Throws<ArgumentException>(() =>
            GitRemoteCommandService.AddRemote(["push"], remoteName));
    }

    [Fact]
    public async Task PushAsync_CancellationDoesNotChangeRemote()
    {
        using var repository = TemporaryRemoteGitRepository.Create();
        var service = new GitRemoteCommandService(repository.GitCliService);
        var local = await new HeadCommitMessageService().GetAsync(repository.ClonePath, default);
        var remoteHead = Assert.IsType<string>(local.FirstParentHash);
        RemoteRepositoryTemplate.WriteRef(repository.BarePath, "refs/heads/master", remoteHead);
        RemoteRepositoryTemplate.WriteRef(Path.Combine(repository.ClonePath, ".git"), "refs/remotes/origin/master", remoteHead);
        Assert.NotEqual(remoteHead, local.Hash);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.PushAsync(
            TestCheckout.At(repository.ClonePath),
            GitPushMode.Normal,
            remoteName: null,
            cancellation.Token));
        Assert.Equal(remoteHead, repository.Head(repository.BarePath));
        Assert.Equal(local.Hash, repository.Head(repository.ClonePath));
    }

    [Fact]
    public async Task AddUpdateAndRemoveAsync_ManageFetchAndPushUrls()
    {
        using var repository = TemporaryRemoteGitRepository.CreateForRefTransfers();
        var service = new GitRemoteCommandService(repository.GitCliService);
        var pushPath = Path.Combine(Path.GetDirectoryName(repository.BarePath)!, "push.git");

        await service.AddAsync(
            TestCheckout.At(repository.ClonePath),
            "backup",
            repository.BarePath,
            pushPath,
            CancellationToken.None);
        Assert.Equal(repository.BarePath, repository.RemoteUrl("backup"));
        Assert.Equal(pushPath, repository.RemoteUrl("backup", push: true));

        await service.UpdateAsync(
            TestCheckout.At(repository.ClonePath),
            "backup",
            "mirror",
            pushPath,
            pushUrl: null,
            CancellationToken.None);
        Assert.Equal(pushPath, repository.RemoteUrl("mirror"));
        Assert.Equal(pushPath, repository.RemoteUrl("mirror", push: true));
        Assert.DoesNotContain("backup", repository.RemoteNames());

        await service.RemoveAsync(TestCheckout.At(repository.ClonePath), "mirror", CancellationToken.None);
        Assert.DoesNotContain("mirror", repository.RemoteNames());
    }

    [Theory]
    [InlineData(" bad", "https://example.invalid/repository.git")]
    [InlineData("backup", "-unsafe")]
    [InlineData("backup", "https://example.invalid/repository.git\nunsafe")]
    public async Task AddAsync_RejectsUnsafeNameOrUrl(string name, string url)
    {
        var directory = Directory.CreateTempSubdirectory("lovelygit-invalid-remote-");
        var sentinel = Path.Combine(directory.FullName, "sentinel.txt");
        await File.WriteAllTextAsync(sentinel, "unchanged");

        try
        {
            await Assert.ThrowsAsync<ArgumentException>(() =>
                new GitRemoteCommandService(new GitCliService()).AddAsync(
                    TestCheckout.At(directory.FullName),
                    name,
                    url,
                    null,
                    CancellationToken.None));
            Assert.Equal("unchanged", await File.ReadAllTextAsync(sentinel));
            Assert.False(Directory.Exists(Path.Combine(directory.FullName, ".git")));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
