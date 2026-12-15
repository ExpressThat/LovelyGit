using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.Worktrees;
using ExpressThat.LovelyGit.Services.NativeMessaging;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.WorkingTree;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;
using LovelyGit.Tests.Git;

namespace LovelyGit.Tests.Data;

[Collection(SavedCheckoutCollection.Name)]
public sealed class CreateWorktreeBoundaryTests
{
    [Theory]
    [InlineData("tag", "local branch")]
    [InlineData("remote", "local branch")]
    [InlineData("busy", "already running")]
    [InlineData("offline destination", "saved")]
    [InlineData("missing tab", "no longer in your saved list")]
    [InlineData("offline source", "reach the saved folder")]
    [InlineData("replacement", "different checkout")]
    [InlineData("metadata", "Git metadata")]
    [InlineData("file", "file")]
    public async Task InvalidRequestLeavesSourceAndDestinationUntouchedAndAllowsRetry(string scenario, string expected)
    {
        using var fixture = new KnownRepositoryFixture();
        var root = fixture.RepositoryPath;
        var tip = InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(root));
        var store = fixture.Repositories;
        var saved = await store.RegisterAsync(root);
        var destination = Path.Combine(fixture.RootPath, "review");
        var away = Path.Combine(fixture.RootPath, "offline");
        var git = Path.Combine(root, ".git");
        var branch = Path.Combine(git, "refs", "heads", "review");
        var source = root;
        var id = saved.Id;
        Guid? destinationId = null;
        switch (scenario)
        {
            case "tag":
                File.WriteAllText(Path.Combine(git, "refs", "tags", "review"), tip + "\n");
                break;
            case "remote":
                Directory.CreateDirectory(Path.Combine(git, "refs", "remotes", "origin"));
                File.WriteAllText(Path.Combine(git, "refs", "remotes", "origin", "review"), tip + "\n");
                File.AppendAllText(Path.Combine(git, "config"),
                    "\n[remote \"origin\"]\n\turl = ../unused\n\tfetch = +refs/heads/*:refs/remotes/origin/*\n");
                break;
            case "offline destination":
                InitializedRepositoryTemplate.CopyInto(Directory.CreateDirectory(destination));
                destinationId = (await store.RegisterAsync(destination)).Id;
                Directory.Move(destination, away);
                break;
            case "missing tab":
                id = Guid.NewGuid();
                break;
            case "offline source":
            case "replacement":
                Directory.Move(root, away);
                source = away;
                if (scenario == "replacement") InitializedRepositoryTemplate.CopyInto(Directory.CreateDirectory(root));
                break;
            case "metadata":
                destination = Path.Combine(git, "objects", "nested");
                break;
            case "file":
                File.WriteAllText(destination, "keep");
                break;
        }

        var sourceGit = Path.Combine(source, ".git");
        if (scenario is not ("tag" or "remote"))
            File.WriteAllText(Path.Combine(sourceGit, "refs", "heads", "review"), tip + "\n");
        var index = File.ReadAllBytes(Path.Combine(sourceGit, "index"));
        var config = File.ReadAllText(Path.Combine(sourceGit, "config"));
        var resolver = new CreateWorktreeCommandResolver(store,
            new GitWorktreeCommandService(new GitOperationService(new GitCliService())));
        var request = Request(id, destination);

        if (scenario == "busy") await store.CommitAsync(id, _ => RejectAsync());
        else await RejectAsync();

        async Task RejectAsync()
        {
            var response = await resolver.Resolve(request);
            Assert.False(Directory.Exists(destination));
            Assert.False(Directory.Exists(Path.Combine(sourceGit, "worktrees")));
            Assert.False(Directory.Exists(Path.Combine(git, "worktrees")));
            Assert.Equal(index, File.ReadAllBytes(Path.Combine(sourceGit, "index")));
            Assert.Equal(config, File.ReadAllText(Path.Combine(sourceGit, "config")));
            Assert.Equal("ref: refs/heads/main", File.ReadAllText(Path.Combine(sourceGit, "HEAD")).Trim());
            if (scenario is "remote" or "tag") Assert.False(File.Exists(branch));
            Assert.False(response.IsSuccess);
            Assert.Equal(request.CommandType, response.CommandType);
            Assert.Equal(request.CommandUniqueId, response.CommandUniqueId);
            Assert.Contains(expected, response.ErrorMessage, StringComparison.OrdinalIgnoreCase);
        }

        if (scenario == "file")
        {
            Assert.Equal("keep", File.ReadAllText(destination));
            File.Delete(destination);
        }
        if (destinationId.HasValue)
        {
            Assert.Equal(destination, (await store.FindSavedEntryAsync(destinationId.Value))!.Path);
            await store.RemoveAsync(destinationId.Value);
        }
        if (scenario == "replacement") Directory.Move(root, Path.Combine(fixture.RootPath, "unrelated"));
        if (source != root)
        {
            Assert.False(Directory.Exists(root));
            Directory.Move(source, root);
        }

        if (scenario is "tag" or "remote") File.WriteAllText(branch, tip + "\n");
        destination = Path.Combine(fixture.RootPath, "review");
        var result = await resolver.Resolve(Request(saved.Id, destination));
        Assert.True(result.IsSuccess, result.ErrorMessage);
        var paths = await TestCheckout.At(destination)(default);
        Assert.Equal(git, paths.GitDirectory);
        Assert.Equal("ref: refs/heads/review", File.ReadAllText(Path.Combine(paths.WorktreeGitDirectory, "HEAD")).Trim());
        Assert.Equal("ref: refs/heads/main", File.ReadAllText(Path.Combine(git, "HEAD")).Trim());
        Assert.Equal(saved.Id, Assert.Single(await store.GetAllAsync()).Id);
    }

    [Fact]
    public async Task BothPathsStayReservedUntilCreationFinishesAndFailuresReleaseThem()
    {
        using var fixture = new KnownRepositoryFixture();
        var store = fixture.Repositories;
        var root = fixture.RepositoryPath;
        InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(root));
        var saved = await store.RegisterAsync(root);
        var other = Path.Combine(fixture.RootPath, "other");
        var destination = Path.Combine(fixture.RootPath, "new");
        var second = await store.RegisterAsync(other);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.CreateWorktreeAsync(saved.Id, destination, async resolve =>
            {
                Assert.Equal(root, (await resolve(default)).WorkTreeDirectory);
                await Assert.ThrowsAsync<InvalidOperationException>(() => store.RemoveAsync(saved.Id));
                await Assert.ThrowsAsync<InvalidOperationException>(() => store.RegisterAsync(destination));
                await Assert.ThrowsAsync<InvalidOperationException>(() =>
                    store.CreateWorktreeAsync(second.Id, destination, _ => Task.CompletedTask));
                await store.RemoveAsync(second.Id);
                throw new InvalidOperationException("Checkout failed");
            }));

        Assert.Equal("Checkout failed", error.Message);
        Assert.False(Directory.Exists(destination));
        Assert.Equal(saved.Id, Assert.Single(await store.GetAllAsync()).Id);
        await store.CreateWorktreeAsync(saved.Id, destination, _ => Task.CompletedTask);
        var newTab = await store.RegisterAsync(destination);
        Assert.Equal(destination, newTab.Path);
        await store.RemoveAsync(saved.Id);
        Assert.Equal(newTab.Id, Assert.Single(await store.GetAllAsync()).Id);
    }

    private static NativeCommand<CreateWorktreeCommandArguments> Request(Guid id, string path) => new()
    {
        CommandType = NativeMessageType.CreateWorktree,
        CommandUniqueId = "new-linked-checkout",
        Arguments = new CreateWorktreeCommandArguments
        {
            RepositoryId = id,
            WorktreePath = path,
            BranchName = "review",
        },
    };
}
