using ExpressThat.LovelyGit.Services.Git.Branches;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.Tags;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.WorkingTree;

namespace LovelyGit.Tests.Git.Cli;

public sealed class MissingRemoteTests
{
    private const string Topic = "refs/heads/topic";
    private const string Release = "refs/tags/release";

    [Fact]
    public async Task RestoringAnIncludedRemoteRetriesOnlyToItsConfiguredPushUrl()
    {
        using var repo = TemporaryRemoteGitRepository.CreateForRefTransfers();
        var root = repo.ClonePath;
        var git = Path.Combine(root, ".git");
        var head = repo.Head(root);
        var decoy = Path.Combine(root, "publish");
        Directory.Move(repo.CreateBareRemoteCopy("decoy", "other"), decoy);
        var push = repo.CreateBareRemoteCopy("actual", "publish-only");
        RemoteRepositoryTemplate.WriteRef(git, Release, head);
        File.AppendAllText(Path.Combine(git, "config"), "\n[include]\n\tpath = destinations\n");
        var tags = new GitTagCommandService(new GitOperationService(repo.GitCliService));
        Task Publish() => tags.PushTagAsync(TestCheckout.At(root), "publish", "release", default);
        var missing = await Assert.ThrowsAsync<InvalidOperationException>(Publish);
        Assert.Contains("publish", missing.Message);
        Assert.False(repo.HasRef(decoy, Release));
        Assert.False(repo.HasRef(repo.BarePath, Release));
        Assert.False(repo.HasRef(push, Release));

        File.WriteAllText(Path.Combine(git, "destinations"),
            $"[remote \"publish\"]\nurl = \"{repo.BarePath.Replace('\\', '/')}\"\n" +
            $"pushurl = \"{push.Replace('\\', '/')}\"\n");
        await Publish();
        Assert.Equal(head, File.ReadAllText(Path.Combine(push, Release)).Trim());
        Assert.Equal(head, File.ReadAllText(Path.Combine(git, Release)).Trim());
        Assert.False(repo.HasRef(decoy, Release));
        Assert.False(repo.HasRef(repo.BarePath, Release));
    }

    [Fact]
    public async Task DefaultPushFollowsTheBranchOverrideAndRejectsADeletedPushDefault()
    {
        using var repo = TemporaryRemoteGitRepository.CreateForRefTransfers();
        var root = repo.ClonePath;
        var git = Path.Combine(root, ".git");
        var config = Path.Combine(git, "config");
        var decoy = Path.Combine(root, "retired");
        Directory.Move(repo.CreateBareRemoteCopy("decoy", "other"), decoy);
        File.AppendAllText(config, "\n[remote]\n\tpushDefault = retired\n[push]\n\tdefault = current\n");
        var sync = new GitRemoteCommandService(repo.GitCliService);
        Task Push() => sync.PushAsync(TestCheckout.At(root), GitPushMode.Normal, null, default);
        var missing = await Assert.ThrowsAsync<InvalidOperationException>(Push);
        Assert.Contains("retired", missing.Message);
        var target = repo.CreateBareRemoteCopy("actual", "unrelated");
        File.Delete(Path.Combine(target, "refs/heads/master"));
        repo.AddRemoteConfig("publish", target);
        File.AppendAllText(config, "\n[branch \"master\"]\n\tpushRemote = publish\n");
        await Push();
        Assert.Equal(repo.Head(root), repo.Head(target));
        Assert.Equal(repo.Head(root), repo.Head(decoy));
    }

    [Theory]
    [InlineData("push branch")]
    [InlineData("delete branch")]
    [InlineData("push tag")]
    [InlineData("delete tag")]
    [InlineData("push")]
    [InlineData("default push")]
    [InlineData("fetch")]
    [InlineData("pull")]
    [InlineData("default pull")]
    [InlineData("pull branch")]
    public async Task LosingTheRemoteNeverSelectsASameNamedFolder(string action)
    {
        using var repo = TemporaryRemoteGitRepository.CreateForRefTransfers();
        var root = repo.ClonePath;
        var git = Path.Combine(root, ".git");
        var decoy = Path.Combine(root, "origin");
        Directory.Move(repo.CreateBareRemoteCopy("decoy", "other"), decoy);
        var head = repo.Head(root);
        var config = Path.Combine(git, "config");
        var original = File.ReadAllText(config);
        var changed = original.Replace("[remote \"origin\"]", "[remote \"retired\"]", StringComparison.Ordinal);
        Assert.NotEqual(original, changed);
        File.WriteAllText(config, changed);
        var draft = Path.Combine(root, "draft.txt");
        File.WriteAllText(draft, "unfinished");
        RemoteRepositoryTemplate.WriteRef(git, Topic, head);
        RemoteRepositoryTemplate.WriteRef(git, Release, head);
        if (action == "delete tag") RemoteRepositoryTemplate.WriteRef(decoy, Release, head);
        if (action == "delete branch") RemoteRepositoryTemplate.WriteRef(decoy, Topic, head);
        if (action is "push" or "default push")
            File.Delete(Path.Combine(decoy, "refs", "heads", "master"));
        if (action.Contains("pull", StringComparison.Ordinal))
        {
            await GitFastImportSnapshotSeeder.SeedCommitAsync(decoy, "refs/heads/master", head,
                "Unrelated", [new GitTestFile("other.txt", "unrelated")]);
        }

        var index = File.ReadAllBytes(Path.Combine(git, "index"));
        var checkout = TestCheckout.At(root);
        var branches = new GitBranchCommandService(repo.GitCliService);
        var tags = new GitTagCommandService(new GitOperationService(repo.GitCliService));
        var sync = new GitRemoteCommandService(repo.GitCliService);
        Task Run() => action switch
        {
            "push branch" => branches.PushBranchAsync(checkout, "origin", "topic", default),
            "delete branch" => branches.DeleteRemoteBranchAsync(checkout, "origin/topic", default),
            "push tag" => tags.PushTagAsync(checkout, "origin", "release", default),
            "delete tag" => tags.DeleteRemoteTagAsync(checkout, "origin", "release", default),
            "push" => sync.PushAsync(checkout, GitPushMode.Normal, "origin", default),
            "default push" => sync.PushAsync(checkout, GitPushMode.Normal, null, default),
            "fetch" => sync.FetchAsync(checkout, "origin", false, default),
            "pull" => sync.PullAsync(checkout, GitPullMode.FastForwardOnly, "origin", default),
            "default pull" => sync.PullAsync(checkout, GitPullMode.FastForwardOnly, null, default),
            "pull branch" => branches.PullBranchAsync(checkout, "master", default),
            _ => throw new ArgumentOutOfRangeException(nameof(action)),
        };

        var error = await Record.ExceptionAsync(Run);
        Assert.Equal(action == "delete tag", repo.HasRef(decoy, Release));
        Assert.Equal(action == "delete branch", repo.HasRef(decoy, Topic));
        Assert.Equal(action is not ("push" or "default push"), repo.HasRef(decoy, "refs/heads/master"));
        Assert.False(File.Exists(Path.Combine(git, "FETCH_HEAD")));
        Assert.Equal(head, repo.Head(root));
        Assert.False(File.Exists(Path.Combine(root, "other.txt")));
        Assert.Equal(changed, File.ReadAllText(config));
        Assert.Equal(index, File.ReadAllBytes(Path.Combine(git, "index")));
        Assert.Equal("unfinished", File.ReadAllText(draft));
        Assert.Equal(head, File.ReadAllText(Path.Combine(git, Topic)).Trim());
        Assert.Equal(head, File.ReadAllText(Path.Combine(git, Release)).Trim());
        Assert.Equal(head, repo.Head(repo.BarePath));
        Assert.False(repo.HasRef(repo.BarePath, Topic));
        Assert.False(repo.HasRef(repo.BarePath, Release));
        var failure = Assert.IsType<InvalidOperationException>(error);
        Assert.Contains("origin", failure.Message);
        Assert.Contains("Manage remotes", failure.Message);
    }
}
