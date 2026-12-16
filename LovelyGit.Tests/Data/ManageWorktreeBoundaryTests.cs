using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.Worktrees;
using ExpressThat.LovelyGit.Services.NativeMessaging;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.WorkingTree;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;
using ExpressThat.LovelyGit.Services.Platform;
using LovelyGit.Tests.Git;

namespace LovelyGit.Tests.Data;

[Collection(SavedCheckoutCollection.Name)]
public sealed class ManageWorktreeBoundaryTests
{
    [Theory]
    [InlineData(WorktreeMutationAction.Lock)]
    [InlineData(WorktreeMutationAction.Unlock)]
    [InlineData(WorktreeMutationAction.Remove)]
    public async Task ConcurrentOperationOnSourceCannotChangeLinkedCheckoutUntilRetry(WorktreeMutationAction action)
    {
        using var fixture = new KnownRepositoryFixture();
        var root = fixture.RepositoryPath;
        var store = fixture.Repositories;
        var tip = InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(root));
        File.WriteAllText(Path.Combine(root, ".git", "refs", "heads", "review"), tip + "\n");
        var source = await store.RegisterAsync(root);
        var path = Path.Combine(fixture.RootPath, "linked");
        var git = new GitCliService();
        await git.ExecuteBufferedAsync(["worktree", "add", "--", path, "review"], root);
        var tab = await store.RegisterAsync(path);
        var admin = (await TestCheckout.At(path)(default)).WorktreeGitDirectory;
        var locked = Path.Combine(admin, "locked");
        var local = Path.Combine(path, "local.txt");
        File.WriteAllText(local, "unsaved");
        if (action == WorktreeMutationAction.Unlock) File.WriteAllText(locked, "offline");
        var resolver = Resolver(fixture);
        var command = new NativeCommand<ManageWorktreeCommandArguments>
        {
            CommandType = NativeMessageType.ManageWorktree,
            CommandUniqueId = "linked",
            Arguments = new ManageWorktreeCommandArguments
            {
                RepositoryId = source.Id,
                WorktreePath = path,
                Action = action,
                LockReason = "Portable",
                Force = true,
                ExpectedWorktreeId = tab.Id,
                ExpectedWorktreeHead = "ref: refs/heads/review",
            },
        };

        await store.CommitAsync(source.Id, async _ =>
        {
            var result = await resolver.Resolve(command);
            Assert.Equal(action == WorktreeMutationAction.Unlock, File.Exists(locked));
            Assert.Equal("unsaved", File.ReadAllText(local));
            Assert.Equal(tab.Id, (await store.FindByIdAsync(tab.Id)).Id);
            Assert.False(result.IsSuccess);
            Assert.Equal(command.CommandUniqueId, result.CommandUniqueId);
            Assert.Equal(command.CommandType, result.CommandType);
            Assert.Contains("already running", result.ErrorMessage);
        });

        var retry = await resolver.Resolve(command);
        Assert.True(retry.IsSuccess, retry.ErrorMessage);
        Assert.Equal(action == WorktreeMutationAction.Lock, File.Exists(locked));
        if (action == WorktreeMutationAction.Remove)
        {
            Assert.False(Directory.Exists(path));
            Assert.Null(await store.FindSavedEntryAsync(tab.Id));
        }
        else
        {
            Assert.Equal("unsaved", File.ReadAllText(local));
            if (File.Exists(locked)) Assert.Equal("Portable", File.ReadAllText(locked).Trim());
        }
    }

    [Theory]
    [InlineData(WorktreeMutationAction.Open)]
    [InlineData(WorktreeMutationAction.Terminal)]
    [InlineData(WorktreeMutationAction.Reveal)]
    [InlineData(WorktreeMutationAction.Lock)]
    [InlineData(WorktreeMutationAction.Unlock)]
    [InlineData(WorktreeMutationAction.Remove)]
    public async Task OfflineSourceReturnsCorrelatedFailureAndLeavesSavedTab(WorktreeMutationAction action)
    {
        using var fixture = new KnownRepositoryFixture();
        var root = fixture.RepositoryPath;
        InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(root));
        var saved = await fixture.Repositories.RegisterAsync(root);
        var parked = Path.Combine(fixture.RootPath, "unmounted");
        var marker = Path.Combine(".git", "HEAD");
        var originalHead = File.ReadAllBytes(Path.Combine(root, marker));
        await FixtureDirectory.MoveAsync(root, parked);
        Assert.False(Path.Exists(root));
        Assert.Equal(originalHead, File.ReadAllBytes(Path.Combine(parked, marker)));
        var command = new NativeCommand<ManageWorktreeCommandArguments>
        {
            CommandType = NativeMessageType.ManageWorktree,
            CommandUniqueId = "unmounted",
            Arguments = new ManageWorktreeCommandArguments
            {
                RepositoryId = saved.Id,
                WorktreePath = Path.Combine(fixture.RootPath, "linked"),
                ExpectedWorktreeHead = "ref: refs/heads/review",
                Action = action,
            },
        };

        var result = await Resolver(fixture).Resolve(command);

        Assert.False(result.IsSuccess);
        Assert.Equal(command.CommandUniqueId, result.CommandUniqueId);
        Assert.Equal(command.CommandType, result.CommandType);
        Assert.Contains("reach the saved folder", result.ErrorMessage);
        Assert.False(Directory.Exists(root));
        Assert.Equal(originalHead, File.ReadAllBytes(Path.Combine(parked, marker)));
        Assert.False(Path.Exists(command.Arguments.WorktreePath));
        Assert.Equal(saved.Id, Assert.Single(await fixture.Repositories.GetAllAsync()).Id);
    }

    private static ManageWorktreeCommandResolver Resolver(KnownRepositoryFixture fixture) =>
        new(fixture.Repositories, new RepositoryRevealService(), new RepositoryTerminalService(),
            new GitWorktreeCommandService(new GitOperationService(new GitCliService())));
}
