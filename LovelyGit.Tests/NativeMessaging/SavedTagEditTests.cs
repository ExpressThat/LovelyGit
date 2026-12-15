using System.Text.Json;
using ExpressThat.LovelyGit.Services;
using ExpressThat.LovelyGit.Services.Data.Repositorys;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.Tags;
using ExpressThat.LovelyGit.Services.NativeMessaging;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.Tags;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;
using LovelyGit.Tests.Data;
using LovelyGit.Tests.Git;
using LovelyGit.Tests.Git.Cli;
using LovelyGit.Tests.Git.Tags;
using Microsoft.Extensions.DependencyInjection;

namespace LovelyGit.Tests.NativeMessaging;

[Collection(SavedCheckoutCollection.Name)]
public sealed class SavedTagEditTests
{
    private const string Tag = "refs/tags/harbor";

    [Theory]
    [InlineData(NativeMessageType.PushTag)]
    [InlineData(NativeMessageType.DeleteRemoteTag)]
    public async Task FailedTransferReleasesTheReservationAndPreservesBothTags(NativeMessageType action)
    {
        using var fixture = new KnownRepositoryFixture();
        using var repo = TemporaryRemoteGitRepository.CreateForRefTransfers();
        var store = fixture.Repositories;
        var saved = await store.RegisterAsync(repo.ClonePath);
        var git = Path.Combine(repo.ClonePath, ".git");
        var head = repo.Head(repo.ClonePath);
        var deleting = action == NativeMessageType.DeleteRemoteTag;
        RemoteRepositoryTemplate.WriteRef(git, Tag, head);
        if (deleting) RemoteRepositoryTemplate.WriteRef(repo.BarePath, Tag, head);

        var offline = new GitTagCommandService((_, _, _, _, _) => throw new IOException("Remote unavailable"));
        AssertFailure(await Execute(store, offline, saved.Id, action, head), action, "Remote unavailable");
        AssertTag(git, true, head);
        AssertTag(repo.BarePath, deleting, head);

        var real = new GitTagCommandService(new GitOperationService(repo.GitCliService));
        var retry = await Execute(store, real, saved.Id, action, head);
        Assert.True(retry.IsSuccess, retry.ErrorMessage);
        AssertTag(git, true, head);
        AssertTag(repo.BarePath, !deleting, head);
    }

    [Fact]
    public async Task MissingArgumentsAndEmptyRepositoryIdReturnTheOriginalCommandId()
    {
        using var fixture = new KnownRepositoryFixture();
        var tags = new GitTagCommandService((_, _, _, _, _) => throw new InvalidOperationException("Started Git"));
        var resolver = new DeleteTagCommandResolver(tags, fixture.Repositories);
        var command = new NativeCommand<DeleteTagCommandArguments>
        {
            CommandUniqueId = "tag-edit",
            CommandType = NativeMessageType.DeleteTag,
        };
        AssertFailure(await resolver.Resolve(command), command.CommandType, "RepositoryId is required");
        command.Arguments = new() { TagName = "harbor" };
        AssertFailure(await resolver.Resolve(command), command.CommandType, "RepositoryId is required");
        Assert.Empty(await fixture.Repositories.GetAllAsync());
    }

    [Theory]
    [InlineData(NativeMessageType.CreateTagAtCommit)]
    [InlineData(NativeMessageType.DeleteTag)]
    [InlineData(NativeMessageType.PushTag)]
    [InlineData(NativeMessageType.DeleteRemoteTag)]
    public async Task TagEditsWaitForCommitAndCanRetryWhenCheckoutIsFree(NativeMessageType action)
    {
        using var fixture = new KnownRepositoryFixture();
        using var repo = TemporaryRemoteGitRepository.CreateForRefTransfers();
        var root = repo.ClonePath;
        var git = Path.Combine(root, ".git");
        var store = fixture.Repositories;
        var saved = await store.RegisterAsync(root);
        var head = repo.Head(root);
        var services = new ServiceCollection().AddLovelyGitServices();
        services.AddSingleton(store);
        services.AddSingleton(repo.GitCliService);
        await using var provider = services.BuildServiceProvider();
        var dispatcher = provider.GetRequiredService<CommandResolver>();
        var local = action != NativeMessageType.CreateTagAtCommit;
        var remote = action == NativeMessageType.DeleteRemoteTag;
        if (local) RemoteRepositoryTemplate.WriteRef(git, Tag, head);
        if (remote) RemoteRepositoryTemplate.WriteRef(repo.BarePath, Tag, head);
        var index = File.ReadAllBytes(Path.Combine(git, "index"));
        File.WriteAllText(Path.Combine(root, "local.txt"), "draft");
        Task<CommandResponseBase> Run() => dispatcher.ResolveCommand(new NativeCommand<JsonElement>
        {
            CommandUniqueId = "tag-edit",
            CommandType = action,
            Arguments = TagArguments(saved.Id, action, head),
        });

        var malformed = await dispatcher.ResolveCommand(new NativeCommand<JsonElement>
        {
            CommandUniqueId = "tag-edit",
            CommandType = action,
            Arguments = JsonElement.Parse("""{"repositoryId":false,"tagName":"harbor","remoteName":"origin"}"""),
        });
        AssertFailure(malformed, action, "repositoryId");
        AssertTag(git, local, head);
        AssertTag(repo.BarePath, remote, head);

        await store.CommitAsync(saved.Id, async _ =>
        {
            AssertFailure(await Run(), action, "already running");
            AssertTag(git, local, head);
            AssertTag(repo.BarePath, remote, head);
        });

        var retry = await Run();
        Assert.True(retry.IsSuccess, retry.ErrorMessage);
        Assert.Equal(action, retry.CommandType);
        Assert.Equal("tag-edit", retry.CommandUniqueId);
        var nowLocal = action != NativeMessageType.DeleteTag;
        var nowRemote = action == NativeMessageType.PushTag;
        AssertTag(git, nowLocal, head);
        AssertTag(repo.BarePath, nowRemote, head);
        await store.RemoveAsync(saved.Id);
        AssertFailure(await Run(), action, "no longer in your saved list");
        AssertTag(git, nowLocal, head);
        AssertTag(repo.BarePath, nowRemote, head);
        Assert.Equal(head, repo.Head(root));
        Assert.Equal(index, File.ReadAllBytes(Path.Combine(git, "index")));
        Assert.Equal("draft", File.ReadAllText(Path.Combine(root, "local.txt")));
    }

    [Fact]
    public async Task MissingOrReplacedCheckoutReturnsRecoverableErrorsWithoutChangingEitherCopy()
    {
        using var fixture = new KnownRepositoryFixture();
        using var repo = TemporaryRemoteGitRepository.CreateForRefTransfers();
        using var other = TemporaryRemoteGitRepository.CreateForRefTransfers();
        var root = repo.ClonePath;
        var head = repo.Head(root);
        var store = fixture.Repositories;
        var saved = await store.RegisterAsync(root);
        var service = new GitTagCommandService(new GitOperationService(repo.GitCliService));
        Assert.Equal(head, other.Head(other.ClonePath));
        foreach (var copy in new[] { repo, other })
        {
            RemoteRepositoryTemplate.WriteRef(Path.Combine(copy.ClonePath, ".git"), Tag, head);
            RemoteRepositoryTemplate.WriteRef(copy.BarePath, Tag, head);
        }

        async Task CheckErrors(string message)
        {
            var actions = new[]
            {
                NativeMessageType.CreateTagAtCommit,
                NativeMessageType.DeleteTag,
                NativeMessageType.PushTag,
                NativeMessageType.DeleteRemoteTag,
            };
            foreach (var action in actions)
            {
                AssertFailure(await Execute(store, service, saved.Id, action, head), action, message);
            }
        }

        var parked = Path.Combine(fixture.RootPath, "original");
        Directory.Move(root, parked);
        try
        {
            await CheckErrors("saved folder");
            Assert.False(Directory.Exists(root));
            Directory.Move(other.ClonePath, root);
            await CheckErrors("different checkout");
            Assert.Equal(saved, Assert.Single(await store.GetAllAsync()));
        }
        finally
        {
            if (Directory.Exists(root) && !Directory.Exists(other.ClonePath)) Directory.Move(root, other.ClonePath);
            Directory.Move(parked, root);
        }

        foreach (var copy in new[] { repo, other })
        {
            AssertTag(Path.Combine(copy.ClonePath, ".git"), true, head);
            AssertTag(copy.BarePath, true, head);
        }
        var retry = await Execute(store, service, saved.Id, NativeMessageType.DeleteTag, head);
        Assert.True(retry.IsSuccess, retry.ErrorMessage);
        AssertTag(Path.Combine(root, ".git"), false, head);
        AssertTag(Path.Combine(other.ClonePath, ".git"), true, head);
        AssertTag(repo.BarePath, true, head);
    }

    private static JsonElement TagArguments(Guid id, NativeMessageType action, string head) =>
        JsonElement.Parse(action switch
        {
            NativeMessageType.CreateTagAtCommit =>
                $$"""{"repositoryId":"{{id}}","tagName":"harbor","commitHash":"{{head}}","isAnnotated":false,"sign":false}""",
            NativeMessageType.DeleteTag => $$"""{"repositoryId":"{{id}}","tagName":"harbor"}""",
            NativeMessageType.PushTag or NativeMessageType.DeleteRemoteTag =>
                $$"""{"repositoryId":"{{id}}","tagName":"harbor","remoteName":"origin"}""",
            _ => throw new ArgumentOutOfRangeException(nameof(action)),
        });

    private static void AssertTag(string git, bool exists, string head)
    {
        var tags = TagTestRefs.Read(git);
        if (exists) Assert.Equal(new KeyValuePair<string, string>("harbor", head), Assert.Single(tags));
        else Assert.Empty(tags);
    }

    private static void AssertFailure(CommandResponseBase response, NativeMessageType action, string reason)
    {
        Assert.False(response.IsSuccess);
        Assert.Equal(action, response.CommandType);
        Assert.Equal("tag-edit", response.CommandUniqueId);
        Assert.Contains(reason, response.ErrorMessage);
    }

    private static Task<CommandResponseBase> Execute(
        KnownGitRepositorysRepository store, GitTagCommandService tags, Guid id, NativeMessageType action, string head)
    {
        ICommandResponder responder = action switch
        {
            NativeMessageType.CreateTagAtCommit => new CreateTagAtCommitCommandResolver(tags, store),
            NativeMessageType.DeleteTag => new DeleteTagCommandResolver(tags, store),
            NativeMessageType.PushTag => new PushTagCommandResolver(tags, store),
            NativeMessageType.DeleteRemoteTag => new DeleteRemoteTagCommandResolver(tags, store),
            _ => throw new ArgumentOutOfRangeException(nameof(action)),
        };
        return responder.Resolve(new NativeCommand<JsonElement>
        {
            CommandUniqueId = "tag-edit",
            CommandType = action,
            Arguments = TagArguments(id, action, head),
        });
    }
}
