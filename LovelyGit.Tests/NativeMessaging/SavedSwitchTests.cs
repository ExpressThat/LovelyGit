using ExpressThat.LovelyGit.Services.Data.Repositorys;
using ExpressThat.LovelyGit.Services.Git.Branches;
using ExpressThat.LovelyGit.Services.Git.Checkout;
using ExpressThat.LovelyGit.Services.NativeMessaging;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.Branches;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.Checkout;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.WorkingTree;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;
using LovelyGit.Tests.Data;
using LovelyGit.Tests.Git;
using LovelyGit.Tests.Git.Cli;

namespace LovelyGit.Tests.NativeMessaging;

[Collection(SavedCheckoutCollection.Name)]
public sealed class SavedSwitchTests
{
    [Fact]
    public async Task MissingCheckoutAndSameCommitReplacementCannotReceiveBranchSwitch()
    {
        using var fixture = new KnownRepositoryFixture();
        using var repository = TemporaryRemoteGitRepository.CreateForLocalBranches();
        using var other = TemporaryRemoteGitRepository.CreateForLocalBranches();
        var root = repository.ClonePath;
        var store = fixture.Repositories;
        var saved = await store.RegisterAsync(root);
        var hash = repository.Head(root);
        Assert.Equal(hash, other.Head(other.ClonePath));
        foreach (var folder in new[] { root, other.ClonePath })
        {
            RemoteRepositoryTemplate.WriteRef(Path.Combine(folder, ".git"), "refs/heads/topic", hash);
        }
        var parked = Path.Combine(fixture.RootPath, "original");
        var index = Path.Combine(root, ".git", "index");
        var otherIndex = File.ReadAllBytes(Path.Combine(other.ClonePath, ".git", "index"));
        File.WriteAllText(Path.Combine(other.ClonePath, "local.txt"), "replacement draft");
        Directory.Move(root, parked);
        try
        {
            var missing = await Execute(store, repository, saved.Id, "branch");
            Assert.False(missing.IsSuccess);
            Assert.Contains("saved folder", missing.ErrorMessage);
            Assert.False(Directory.Exists(root));
            Directory.Move(other.ClonePath, root);
            var replaced = await Execute(store, repository, saved.Id, "branch");
            Assert.False(replaced.IsSuccess);
            Assert.Contains("different checkout", replaced.ErrorMessage);
            Assert.Equal("ref: refs/heads/master", ReadHead(root));
            Assert.Equal(otherIndex, File.ReadAllBytes(index));
            Assert.Equal("replacement draft", File.ReadAllText(Path.Combine(root, "local.txt")));
            Assert.Equal(saved, Assert.Single(await store.GetAllAsync()));
        }
        finally
        {
            if (Directory.Exists(root) && !Directory.Exists(other.ClonePath)) Directory.Move(root, other.ClonePath);
            Directory.Move(parked, root);
        }

        Assert.Equal("ref: refs/heads/master", ReadHead(root));
        var retry = await Execute(store, repository, saved.Id, "branch");
        Assert.True(retry.IsSuccess, retry.ErrorMessage);
        Assert.Equal("ref: refs/heads/topic", ReadHead(root));
        Assert.Equal("ref: refs/heads/master", ReadHead(other.ClonePath));
    }

    [Theory]
    [InlineData("branch", "refs/remotes/origin/topic", "refs/heads/topic")]
    [InlineData("tag", "refs/heads/topic", "refs/tags/topic")]
    [InlineData("remote", "refs/heads/origin/topic", "refs/remotes/origin/topic")]
    public async Task DisappearedSelectionCannotFallBackToAnotherKindOfRef(
        string action, string otherRef, string missingRef)
    {
        using var fixture = new KnownRepositoryFixture();
        using var repository = TemporaryRemoteGitRepository.CreateForLocalBranches();
        var store = fixture.Repositories;
        var root = repository.ClonePath;
        var git = Path.Combine(root, ".git");
        var saved = await store.RegisterAsync(root);
        var hash = repository.Head(root);
        RemoteRepositoryTemplate.WriteRef(git, otherRef, hash);
        var file = Path.Combine(root, "local.txt");
        File.WriteAllText(file, "edited");
        var index = File.ReadAllBytes(Path.Combine(git, "index"));
        var config = File.ReadAllText(Path.Combine(git, "config"));

        var missing = await Execute(store, repository, saved.Id, action);
        Assert.False(missing.IsSuccess);
        Assert.Contains("topic", missing.ErrorMessage);
        Assert.Contains("Refresh", missing.ErrorMessage);
        Assert.DoesNotContain("discard", missing.ErrorMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("ref: refs/heads/master", ReadHead(root));
        Assert.Equal("edited", File.ReadAllText(file));
        Assert.Equal(index, File.ReadAllBytes(Path.Combine(git, "index")));
        Assert.Equal(config, File.ReadAllText(Path.Combine(git, "config")));
        Assert.False(repository.HasRef(root, missingRef));
        Assert.False(repository.HasRef(root, "refs/heads/new-branch"));
        Assert.True(repository.HasRef(root, otherRef));

        RemoteRepositoryTemplate.WriteRef(git, missingRef, hash);
        var retry = await Execute(store, repository, saved.Id, action);
        Assert.True(retry.IsSuccess, retry.ErrorMessage);
        Assert.Equal(ExpectedHead(action, hash), ReadHead(root));
        Assert.Equal("edited", File.ReadAllText(file));
        if (action == "remote")
        {
            var tracking = await GitBranchUpstreamConfigReader.ReadAsync(git, default);
            Assert.Equal("origin/topic", Assert.Single(tracking, item => item.BranchName == "new-branch").UpstreamName);
        }
    }

    [Theory]
    [InlineData("branch")]
    [InlineData("remote")]
    [InlineData("commit")]
    [InlineData("tag")]
    [InlineData("create")]
    [InlineData("create only")]
    public async Task SwitchAndCreateWaitForCommitAndHandleRemovedTabs(string action)
    {
        using var fixture = new KnownRepositoryFixture();
        using var repository = TemporaryRemoteGitRepository.CreateForLocalBranches();
        var root = repository.ClonePath;
        var git = Path.Combine(root, ".git");
        var store = fixture.Repositories;
        var saved = await store.RegisterAsync(root);
        var hash = repository.Head(root);
        RemoteRepositoryTemplate.WriteRef(git, "refs/heads/topic", hash);
        RemoteRepositoryTemplate.WriteRef(git, "refs/tags/topic", hash);
        RemoteRepositoryTemplate.WriteRef(git, "refs/remotes/origin/topic", hash);
        var file = Path.Combine(root, "local.txt");
        File.WriteAllText(file, "unsaved");
        var index = File.ReadAllBytes(Path.Combine(git, "index"));
        var config = File.ReadAllText(Path.Combine(git, "config"));

        await store.CommitAsync(saved.Id, async _ =>
        {
            var result = await Execute(store, repository, saved.Id, action);
            Assert.False(result.IsSuccess);
            Assert.Contains("already running", result.ErrorMessage);
            Assert.Equal("ref: refs/heads/master", ReadHead(root));
            Assert.Equal(index, File.ReadAllBytes(Path.Combine(git, "index")));
            Assert.Equal(config, File.ReadAllText(Path.Combine(git, "config")));
            Assert.False(repository.HasRef(root, "refs/heads/new-branch"));
            Assert.Equal("unsaved", File.ReadAllText(file));
        });

        var retry = await Execute(store, repository, saved.Id, action);
        Assert.True(retry.IsSuccess, retry.ErrorMessage);
        Assert.Equal(ExpectedHead(action, hash), ReadHead(root));
        Assert.Equal(action is "create" or "create only" or "remote", repository.HasRef(root, "refs/heads/new-branch"));
        await store.RemoveAsync(saved.Id);
        var removed = await Execute(store, repository, saved.Id, action);
        Assert.False(removed.IsSuccess);
        Assert.Contains("no longer in your saved list", removed.ErrorMessage);
        Assert.Equal(ExpectedHead(action, hash), ReadHead(root));
        Assert.Equal("unsaved", File.ReadAllText(file));
    }

    private static string ExpectedHead(string action, string hash) => action switch
    {
        "commit" or "tag" => hash,
        "branch" => "ref: refs/heads/topic",
        "create only" => "ref: refs/heads/master",
        _ => "ref: refs/heads/new-branch",
    };

    private static string ReadHead(string root) => File.ReadAllText(Path.Combine(root, ".git", "HEAD")).Trim();

    private static Task<CommandResponseBase> Execute(
        KnownGitRepositorysRepository store, TemporaryRemoteGitRepository repo, Guid id, string action)
    {
        var branch = new GitBranchCommandService(repo.GitCliService);
        var checkout = new GitCheckoutCommandService(repo.GitCliService);
        return action switch
        {
            "branch" => new CheckoutBranchCommandResolver(checkout, store).Resolve(
                new NativeCommand<CheckoutBranchCommandArguments>
                {
                    CommandUniqueId = action, CommandType = NativeMessageType.CheckoutBranch,
                    Arguments = new() { RepositoryId = id, BranchName = "topic" },
                }),
            "remote" => new CheckoutRemoteBranchCommandResolver(checkout, store).Resolve(
                new NativeCommand<CheckoutRemoteBranchCommandArguments>
                {
                    CommandUniqueId = action, CommandType = NativeMessageType.CheckoutRemoteBranch,
                    Arguments = new() { RepositoryId = id, RemoteBranchName = "origin/topic", LocalBranchName = "new-branch" },
                }),
            "tag" => new CheckoutTagCommandResolver(checkout, store).Resolve(
                new NativeCommand<CheckoutTagCommandArguments>
                {
                    CommandUniqueId = action, CommandType = NativeMessageType.CheckoutTag,
                    Arguments = new() { RepositoryId = id, TagName = "topic", ExpectedCommitHash = repo.Head(repo.ClonePath) },
                }),
            "commit" => new CheckoutCommitCommandResolver(checkout, store).Resolve(
                new NativeCommand<CheckoutCommitCommandArguments>
                {
                    CommandUniqueId = action, CommandType = NativeMessageType.CheckoutCommit,
                    Arguments = new() { RepositoryId = id, CommitHash = repo.Head(repo.ClonePath) },
                }),
            _ => new CreateBranchCommandResolver(branch, store).Resolve(new NativeCommand<CreateBranchCommandArguments>
            {
                CommandUniqueId = action, CommandType = NativeMessageType.CreateBranch,
                Arguments = new() { RepositoryId = id, BranchName = "new-branch", Checkout = action == "create" },
            }),
        };
    }
}
