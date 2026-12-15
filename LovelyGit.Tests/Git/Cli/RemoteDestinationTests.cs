using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Remotes;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.WorkingTree;
using LovelyGit.Tests.Git.WorkingTree;

namespace LovelyGit.Tests.Git.Cli;

public sealed class RemoteDestinationTests
{
    private const string Remotes = "remote.publish.url\npublish.git\0remote.source.url\nsource.git\0";

    [Fact]
    public void ExplicitSelectionAndBranchPushOverrideTakePrecedenceOverDefaults()
    {
        const string config = Remotes + "branch.release.v1.remote\nsource\0remote.pushdefault\nmissing\0";
        GitRemoteDestination.RequireDestination(config, "release.v1", "source", GitTransfer.Push);
        GitRemoteDestination.RequireDestination(config, "release.v1", null, GitTransfer.Pull);
        GitRemoteDestination.RequireDestination(config + "branch.release.v1.pushremote\npublish\0",
            "release.v1", null, GitTransfer.Push);
        var failure = Assert.Throws<InvalidOperationException>(() =>
            GitRemoteDestination.RequireDestination(config, "release.v1", null, GitTransfer.Push));
        Assert.Contains("missing", failure.Message);
    }

    [Fact]
    public void DefaultResolutionHonorsLocalTrackingSingleRemoteAndDirection()
    {
        GitRemoteDestination.RequireDestination("branch.local.remote\n.\0", "local", null, GitTransfer.Pull);
        GitRemoteDestination.RequireDestination("remote.only.url\nlocal.git\0", "master", null, GitTransfer.Push);
        GitRemoteDestination.RequireDestination("remote.mirror.pushurl\nlocal.git\0", "master", "mirror", GitTransfer.Push);
        var pull = Assert.Throws<InvalidOperationException>(() =>
            GitRemoteDestination.RequireDestination("remote.mirror.pushurl\nlocal.git\0", "master", "mirror", GitTransfer.Pull));
        Assert.Contains("mirror", pull.Message);
        var ambiguous = Assert.Throws<InvalidOperationException>(() =>
            GitRemoteDestination.RequireDestination(Remotes, null, null, GitTransfer.Push));
        Assert.Contains("Manage remotes", ambiguous.Message);
    }

    [Fact]
    public void FetchAllRejectsAnIncompleteDestinationUnlessThatRemoteIsExcluded()
    {
        const string config = Remotes + "remote.archive.fetch\n+refs/heads/*:refs/remotes/archive/*\0";
        var error = Assert.Throws<InvalidOperationException>(() =>
            GitRemoteDestination.RequireDestination(config, null, null, GitTransfer.Fetch));
        Assert.Contains("archive", error.Message);
        GitRemoteDestination.RequireDestination(config + "remote.archive.skipfetchall\ntrue\0",
            null, null, GitTransfer.Fetch);
        GitRemoteDestination.RequireDestination(config + "remote.archive.skipdefaultupdate\0",
            null, null, GitTransfer.Fetch);
    }

    [Fact]
    public async Task FetchAllWithNoDestinationsDoesNotReportSuccessAndCanRetry()
    {
        using var repo = TemporaryRemoteGitRepository.CreateForRefTransfers();
        var root = repo.ClonePath;
        var head = repo.Head(root);
        var config = "";
        var sent = new List<string>();
        var service = new GitRemoteCommandService((_, args, _) =>
        {
            sent.Add(string.Join(" ", args));
            return Task.CompletedTask;
        }, (_, _) => Task.FromResult(config));
        Task Fetch() => service.FetchAsync(TestCheckout.At(root), null, true, default);

        var missing = await Assert.ThrowsAsync<InvalidOperationException>(Fetch);
        Assert.Contains("Manage remotes", missing.Message);
        config = "remote.archive.url\narchive.git\0remote.archive.skipfetchall\nyes\0";
        var skipped = await Assert.ThrowsAsync<InvalidOperationException>(Fetch);
        Assert.Contains("excluded", skipped.Message);
        Assert.Empty(sent);
        Assert.Equal(head, repo.Head(root));
        Assert.False(File.Exists(Path.Combine(root, ".git", "FETCH_HEAD")));
        config += "remote.source.url\nsource.git\0";
        await Fetch();
        Assert.Equal("fetch --all --prune", Assert.Single(sent));
    }

    [Fact]
    public void AnInvalidBranchRemoteDoesNotEchoAUrl()
    {
        const string config = "branch.main.remote\nhttps://user:secret@example.invalid/repo\0";
        var error = Assert.Throws<InvalidOperationException>(() =>
            GitRemoteDestination.RequireDestination(config, "main", null, GitTransfer.Pull));
        Assert.Contains("Manage remotes", error.Message);
        Assert.DoesNotContain("secret", error.Message);
        Assert.DoesNotContain("example.invalid", error.Message);
    }

    [Theory]
    [InlineData("remote.origin.url\n\0")]
    [InlineData("remote.Origin.url\nremote.git\0")]
    [InlineData("remote.origin.fetch\n+refs/heads/*:refs/remotes/origin/*\0")]
    [InlineData("remote.origin.url\nremote.git\0remote.origin.url\n\0")]
    [InlineData("remote.origin.password\nsecret\0")]
    public void MissingOrClearedFetchUrlCannotAuthorizeTheName(string config)
    {
        var failure = Assert.Throws<InvalidOperationException>(() =>
            GitRemoteDestination.RequireDestination(config, null, "origin", GitTransfer.Fetch));
        Assert.Contains("origin", failure.Message);
        Assert.DoesNotContain("secret", failure.Message);
    }

    [Theory]
    [InlineData("[remote \"origin\"]\nurl = # missing\n")]
    [InlineData("[remote \"origin\"]\nurl = \"\"\n")]
    [InlineData("[remote \"origin\"]\n[remote \"other\"] # note\nurl = local.git\n")]
    [InlineData("[remote \"other\"]\nurl = first\\\n[remote \"origin\"]\nurl = local.git\n")]
    [InlineData("[remote \"origin\"]\nurl = local.git\n[includeIf \"onbranch:main\"]\npath = remotes\n")]
    [InlineData("[extensions]\nworktreeConfig = true\n[remote \"origin\"]\nurl = first.git\n")]
    public async Task NativeCheckDefersUncertainConfigurationToGit(string config)
    {
        using var folder = TemporaryDirectory.Create("lovelygit-remote-parse-");
        var file = Path.Combine(folder.Path, "config");
        File.WriteAllText(file, config);
        Assert.False(await GitRemoteUrlCheck.HasSimpleUrlAsync(folder.Path, "origin", default));
        Assert.Equal(config, File.ReadAllText(file));
    }

    [Fact]
    public async Task LocalNameIsMatchedWithoutStartingAConfigProcess()
    {
        using var repo = TemporaryRemoteGitRepository.CreateForRefTransfers();
        var commands = new List<string>();
        var service = new GitRemoteCommandService((_, args, _) =>
        {
            commands.Add(string.Join(" ", args));
            return Task.CompletedTask;
        }, (_, _) => throw new Xunit.Sdk.XunitException("Unexpected config process"));
        await service.FetchAsync(TestCheckout.At(repo.ClonePath), "origin", true, default);
        Assert.Equal("fetch --prune origin", Assert.Single(commands));
        Assert.Equal(repo.Head(repo.ClonePath), repo.Head(repo.BarePath));
    }

    [Fact]
    public async Task InvalidConfigCannotLeakItsContentsOrStartThePush()
    {
        using var repo = TemporaryRemoteGitRepository.CreateForRefTransfers();
        var root = repo.ClonePath;
        var config = Path.Combine(root, ".git", "config");
        var original = File.ReadAllText(config);
        var sent = 0;
        var service = new GitRemoteCommandService((_, _, _) =>
        {
            sent++;
            return Task.CompletedTask;
        }, repo.GitCliService.ReadTransferConfigAsync);
        Task Push() => service.PushAsync(TestCheckout.At(root), GitPushMode.Normal, null, default);
        File.AppendAllText(config, "\n[include]\n\tpath = invalid\n");
        File.WriteAllText(Path.Combine(root, ".git", "invalid"), "[remote \"not-closed secret\n");
        var failure = await Assert.ThrowsAsync<InvalidOperationException>(Push);
        Assert.DoesNotContain("secret", failure.Message);
        Assert.Contains("verify", failure.Message);
        Assert.Equal(0, sent);
        File.WriteAllText(config, original);
        await Push();
        Assert.Equal(1, sent);
    }
}
