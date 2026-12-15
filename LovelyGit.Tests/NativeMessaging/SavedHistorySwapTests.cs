using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Operations;
using ExpressThat.LovelyGit.Services.Git.Rebase;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using ExpressThat.LovelyGit.Services.NativeMessaging;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.Rebase;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.RepositoryOperations;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;
using LovelyGit.Tests.Data;
using LovelyGit.Tests.Git;
using LovelyGit.Tests.Git.Cli;

namespace LovelyGit.Tests.NativeMessaging;

[Collection(SavedCheckoutCollection.Name)]
public sealed class SavedHistorySwapTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task LostCheckoutAfterGitCannotAcknowledgeOrCleanAnotherRebase(bool abort)
    {
        using var fixture = new KnownRepositoryFixture();
        using var original = TemporaryRemoteGitRepository.CreateForLocalBranches();
        using var other = TemporaryRemoteGitRepository.CreateForLocalBranches();
        var store = fixture.Repositories;
        var root = original.ClonePath;
        var git = Path.Combine(root, ".git");
        var saved = await store.RegisterAsync(root);
        var parked = Path.Combine(fixture.RootPath, "parked");
        var marker = Directory.CreateDirectory(Path.Combine(git, "rebase-merge"));
        File.WriteAllText(Path.Combine(marker.FullName, "msgnum"), "1");
        var review = await TestCheckout.ReviewIdAsync(root);
        var todo = SeedOtherPlan(other.ClonePath);
        var head = other.Head(other.ClonePath);
        var service = new GitRepositoryOperationService(async (name, args, folder, _, _) =>
        {
            Assert.Equal(root, folder);
            Assert.Equal(abort ? "--abort" : "--continue", args[^1]);
            var busy = await Assert.ThrowsAsync<InvalidOperationException>(() => store.RemoveAsync(saved.Id));
            Assert.Contains("already running", busy.Message);
            Directory.Move(root, parked);
            Directory.Move(other.ClonePath, root);
            return new GitOperationResult(name, folder, args, "", "", 0, default, default, null);
        });

        var request = new NativeCommand<RepositoryOperationCommandArguments>
        {
            CommandType = abort ? NativeMessageType.AbortRepositoryOperation : NativeMessageType.ContinueRepositoryOperation,
            CommandUniqueId = "recover",
            Arguments = new()
            {
                RepositoryId = saved.Id,
                Operation = GitRepositoryOperationKind.Rebase,
                ExpectedOperationId = review,
            },
        };
        try
        {
            var result = abort
                ? await new AbortRepositoryOperationCommandResolver(service, store).Resolve(request)
                : await new ContinueRepositoryOperationCommandResolver(service, store).Resolve(request);
            Assert.False(result.IsSuccess);
            Assert.Contains("Git may have changed", result.ErrorMessage);
            Assert.Contains("different checkout", result.ErrorMessage);
            Assert.Equal("unrelated", File.ReadAllText(Path.Combine(root, todo)));
            Assert.Equal(head, other.Head(root));
        }
        finally
        {
            Restore(root, parked, other.ClonePath);
        }
        Assert.Equal(review, await TestCheckout.ReviewIdAsync(root));
        await store.RemoveAsync(saved.Id);
        Assert.Empty(await store.GetAllAsync());
    }

    [Fact]
    public async Task SwappingAfterWritingThePlanPreventsLaunchAndLeavesReplacementUntouched()
    {
        using var fixture = new KnownRepositoryFixture();
        using var original = TemporaryRemoteGitRepository.CreateForLocalBranches();
        using var other = TemporaryRemoteGitRepository.CreateForLocalBranches();
        var root = original.ClonePath;
        var store = fixture.Repositories;
        var saved = await store.RegisterAsync(root);
        var head = await new HeadCommitMessageService().GetAsync(root, default);
        var parked = Path.Combine(fixture.RootPath, "parked");
        var unrelated = SeedOtherPlan(other.ClonePath);
        var service = new GitInteractiveRebaseService(new GitOperationService(original.GitCliService), todo =>
        {
            Assert.Contains(head.Hash, File.ReadAllText(todo));
            Directory.Move(root, parked);
            Directory.Move(other.ClonePath, root);
            return "false";
        });
        var request = new NativeCommand<StartInteractiveRebaseCommandArguments>
        {
            CommandUniqueId = "rebase",
            CommandType = NativeMessageType.StartInteractiveRebase,
            Arguments = new()
            {
                RepositoryId = saved.Id,
                BaseCommitHash = Assert.IsType<string>(head.FirstParentHash),
                Plan = [new() { Hash = head.Hash, Action = InteractiveRebaseAction.Pick }],
            },
        };
        try
        {
            var result = await new StartInteractiveRebaseCommandResolver(service, store).Resolve(request);
            Assert.False(result.IsSuccess);
            Assert.Contains("different checkout", result.ErrorMessage);
            Assert.Equal("unrelated", File.ReadAllText(Path.Combine(root, unrelated)));
            Assert.Equal(head.Hash, other.Head(root));
            Assert.False(Directory.Exists(Path.Combine(root, ".git", "rebase-merge")));
        }
        finally
        {
            Restore(root, parked, other.ClonePath);
        }
        Assert.Equal(head.Hash, original.Head(root));
        Assert.Equal(saved, await store.FindByIdAsync(saved.Id));
    }

    [Fact]
    public async Task OperationReadsDoNotReserveTheCheckoutAndDiscardAResultIfTheTabIsRemoved()
    {
        using var fixture = new KnownRepositoryFixture();
        using var repo = TemporaryRemoteGitRepository.CreateForLocalBranches();
        var store = fixture.Repositories;
        var saved = await store.RegisterAsync(repo.ClonePath);
        var head = repo.Head(repo.ClonePath);
        await store.CommitAsync(saved.Id, async _ =>
        {
            var result = await store.ReadVerifiedCheckoutAsync(saved.Id, paths =>
                GitOperationReview.ReadAsync(paths, default));
            Assert.Null(result);
        });

        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.ReadVerifiedCheckoutAsync(saved.Id, async paths =>
            {
                await store.RemoveAsync(saved.Id);
                return paths.WorkTreeDirectory;
            }));
        Assert.Contains("saved path changed", failure.Message);
        Assert.Empty(await store.GetAllAsync());
        Assert.Equal(head, repo.Head(repo.ClonePath));
    }

    private static string SeedOtherPlan(string root)
    {
        var plan = Path.Combine(".git", "lovelygit", "rebase", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, plan));
        var todo = Path.Combine(plan, "todo");
        File.WriteAllText(Path.Combine(root, todo), "unrelated");
        return todo;
    }

    private static void Restore(string root, string parked, string other)
    {
        if (!Directory.Exists(parked)) return;
        if (Directory.Exists(root) && !Directory.Exists(other)) Directory.Move(root, other);
        Directory.Move(parked, root);
    }
}
