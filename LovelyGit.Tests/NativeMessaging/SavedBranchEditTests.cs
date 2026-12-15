using ExpressThat.LovelyGit.Services.Git.Branches;
using ExpressThat.LovelyGit.Services.NativeMessaging;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.Branches;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;
using LovelyGit.Tests.Data;
using LovelyGit.Tests.Git;
using LovelyGit.Tests.Git.Cli;

namespace LovelyGit.Tests.NativeMessaging;

[Collection(SavedCheckoutCollection.Name)]
public sealed class SavedBranchEditTests
{
    [Theory]
    [InlineData("rename")]
    [InlineData("delete")]
    [InlineData("push")]
    [InlineData("delete remote")]
    [InlineData("track")]
    [InlineData("untrack")]
    public async Task BranchEditCannotRaceCommitAndReleasesCheckoutAfterSuccess(string action)
    {
        using var fixture = new KnownRepositoryFixture();
        using var repository = action is "push" or "delete remote"
            ? TemporaryRemoteGitRepository.CreateForRefTransfers()
            : TemporaryRemoteGitRepository.CreateForLocalBranches();
        var root = repository.ClonePath;
        var git = Path.Combine(root, ".git");
        var store = fixture.Repositories;
        var saved = await store.RegisterAsync(root);
        var service = new GitBranchCommandService(repository.GitCliService);
        var localHead = repository.Head(root);
        const string topic = "refs/heads/topic";
        var deletingRemote = action == "delete remote";
        RemoteRepositoryTemplate.WriteRef(git, topic, localHead);
        if (deletingRemote)
        {
            RemoteRepositoryTemplate.WriteRef(repository.BarePath, topic, localHead);
            repository.WriteRemoteTrackingRef("origin", "topic");
        }
        var config = File.ReadAllText(Path.Combine(git, "config"));

        Task<CommandResponseBase> Execute() => action switch
        {
            "rename" => new RenameBranchCommandResolver(service, store).Resolve(new NativeCommand<RenameBranchCommandArguments>
            {
                CommandUniqueId = action, CommandType = NativeMessageType.RenameBranch,
                Arguments = new() { RepositoryId = saved.Id, BranchName = "topic", NewBranchName = "renamed" },
            }),
            "delete" => new DeleteBranchCommandResolver(service, store).Resolve(new NativeCommand<DeleteBranchCommandArguments>
            {
                CommandUniqueId = action, CommandType = NativeMessageType.DeleteBranch,
                Arguments = new() { RepositoryId = saved.Id, BranchName = "topic" },
            }),
            "push" => new PushBranchCommandResolver(service, store).Resolve(new NativeCommand<PushBranchCommandArguments>
            {
                CommandUniqueId = action, CommandType = NativeMessageType.PushBranch,
                Arguments = new() { RepositoryId = saved.Id, BranchName = "topic", RemoteName = "origin" },
            }),
            "delete remote" => new DeleteRemoteBranchCommandResolver(service, store).Resolve(
                new NativeCommand<DeleteRemoteBranchCommandArguments>
                {
                    CommandUniqueId = action, CommandType = NativeMessageType.DeleteRemoteBranch,
                    Arguments = new() { RepositoryId = saved.Id, RemoteBranchName = "origin/topic" },
                }),
            _ => new ManageBranchUpstreamCommandResolver(store, service).Resolve(
                new NativeCommand<ManageBranchUpstreamCommandArguments>
                {
                    CommandUniqueId = action, CommandType = NativeMessageType.ManageBranchUpstream,
                    Arguments = new()
                    {
                        RepositoryId = saved.Id,
                        BranchName = action == "track" ? "topic" : "master",
                        UpstreamName = action == "track" ? "origin/master" : null,
                    },
                }),
        };

        await store.CommitAsync(saved.Id, async _ =>
        {
            var busy = await Execute();
            Assert.False(busy.IsSuccess);
            Assert.Contains("already running", busy.ErrorMessage);
            Assert.True(repository.HasRef(root, topic));
            Assert.False(repository.HasRef(root, "refs/heads/renamed"));
            Assert.Equal(deletingRemote, repository.HasRef(repository.BarePath, topic));
            Assert.Equal(config, File.ReadAllText(Path.Combine(git, "config")));
        });

        var retry = await Execute();
        Assert.True(retry.IsSuccess, retry.ErrorMessage);
        Assert.Equal(localHead, repository.Head(root));
        Assert.Equal(action is not ("rename" or "delete"), repository.HasRef(root, topic));
        Assert.Equal(action == "rename", repository.HasRef(root, "refs/heads/renamed"));
        Assert.Equal(action == "push", repository.HasRef(repository.BarePath, topic));
        Assert.Equal(action == "push", repository.HasRef(root, "refs/remotes/origin/topic"));
        var upstreams = await GitBranchUpstreamConfigReader.ReadAsync(git, default);
        if (action == "untrack") Assert.Empty(upstreams);
        if (action is "track" or "push")
        {
            var tracked = Assert.Single(upstreams, item => item.BranchName == "topic");
            Assert.Equal(action == "push" ? "origin/topic" : "origin/master", tracked.UpstreamName);
        }
        await store.RemoveAsync(saved.Id);
        var removed = await Execute();
        Assert.False(removed.IsSuccess);
        Assert.Contains("no longer in your saved list", removed.ErrorMessage);
        Assert.Equal(action == "push", repository.HasRef(repository.BarePath, topic));
    }
}
