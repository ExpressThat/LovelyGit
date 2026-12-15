using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.Reset;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using ExpressThat.LovelyGit.Services.Git.WorkingTree.Models;
using ExpressThat.LovelyGit.Services.NativeMessaging;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.WorkingTree;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;
using LovelyGit.Tests.Data;
using LovelyGit.Tests.Git.RepositoryOperations;

namespace LovelyGit.Tests.NativeMessaging;

[Collection(SavedCheckoutCollection.Name)]
public sealed class CommitReviewTests
{
    [Fact]
    public async Task DetachedAmendMustBeReviewedWhileDetached()
    {
        using var repo = TestRepository.Create();
        var hash = await repo.GetHeadHashAsync();
        var headPath = Path.Combine(repo.Path, ".git", "HEAD");
        var main = Path.Combine(repo.Path, ".git", "refs", "heads", "main");
        File.WriteAllText(headPath, hash + "\n");
        var messages = new HeadCommitMessageService();
        var preview = await messages.GetAsync(repo.Path, default);
        Assert.Equal("HEAD", preview.HeadReference);
        var service = new WorkingTreeIndexService(repo.Git);
        var resolve = LovelyGit.Tests.Git.TestCheckout.At(repo.Path);
        foreach (var reference in new[] { null, "", "refs/heads/main" })
        {
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                service.CommitStagedChangesAsync(resolve, "New title", "", true, false, default, hash, reference));
            Assert.Contains("branch changed", error.Message);
            Assert.Equal(hash, File.ReadAllText(headPath).Trim());
        }
        await service.CommitStagedChangesAsync(resolve, "New title", "", true, false, default,
            preview.Hash, preview.HeadReference);
        Assert.Equal("New title", (await messages.GetAsync(repo.Path, default)).Title);
        Assert.Equal(hash, File.ReadAllText(main).Trim());
    }

    [Fact]
    public async Task UndoRechecksTheBranchAfterReadingThePreview()
    {
        using var repo = TestRepository.CreateWithConflictBranches(out _);
        var git = Path.Combine(repo.Path, ".git");
        var main = Path.Combine(git, "refs", "heads", "main");
        var other = Path.Combine(git, "refs", "heads", "other");
        var original = File.ReadAllText(main);
        File.WriteAllText(other, original);
        var messages = new HeadCommitMessageService();
        var preview = await messages.GetAsync(repo.Path, default);
        var undo = new UndoLastCommitService(messages, new GitResetCommandService(new GitOperationService(repo.Git)));
        var checks = 0;
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => undo.UndoAsync(token =>
        {
            if (++checks == 2) File.WriteAllText(Path.Combine(git, "HEAD"), "ref: refs/heads/other\n");
            return LovelyGit.Tests.Git.TestCheckout.At(repo.Path)(token);
        }, preview.Hash, preview.HeadReference, default));
        Assert.Contains("branch changed", error.Message);
        Assert.Equal(original, File.ReadAllText(main));
        Assert.Equal(original, File.ReadAllText(other));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ChangingBranchesAtTheSameCommitRequiresANewReview(bool amend)
    {
        using var fixture = new KnownRepositoryFixture();
        using var repo = TestRepository.CreateWithConflictBranches(out _);
        var store = fixture.Repositories;
        var entry = await store.RegisterAsync(repo.Path);
        var git = Path.Combine(repo.Path, ".git");
        var head = Path.Combine(git, "HEAD");
        var main = Path.Combine(git, "refs", "heads", "main");
        var alternate = Path.Combine(git, "refs", "heads", "backup");
        var original = File.ReadAllText(main);
        var index = File.ReadAllBytes(Path.Combine(git, "index"));
        var messages = new HeadCommitMessageService();
        var preview = new GetHeadCommitMessageCommandResolver(store, messages);
        var undo = new UndoLastCommitCommandResolver(store,
            new UndoLastCommitService(messages, new GitResetCommandService(new GitOperationService(repo.Git))));
        var write = new CommitStagedChangesCommandResolver(store, new WorkingTreeIndexService(repo.Git));

        async Task<HeadCommitMessageResponse> Read()
        {
            var response = await preview.Resolve(new NativeCommand<GetHeadCommitMessageCommandArguments>
            {
                CommandType = NativeMessageType.GetHeadCommitMessage,
                CommandUniqueId = "preview",
                Arguments = new() { RepositoryId = entry.Id },
            });
            Assert.True(response.IsSuccess, response.ErrorMessage);
            return Assert.IsType<CommandResponse<HeadCommitMessageResponse>>(response).Result!;
        }

        Task<CommandResponseBase> Submit(HeadCommitMessageResponse review) => amend
            ? write.Resolve(new NativeCommand<CommitStagedChangesCommandArguments>
            {
                CommandType = NativeMessageType.CommitStagedChanges,
                CommandUniqueId = "submit",
                Arguments = new()
                {
                    RepositoryId = entry.Id, Amend = true, Title = "Reworded",
                    ExpectedHeadHash = review.Hash, ExpectedHeadReference = review.HeadReference,
                },
            })
            : undo.Resolve(new NativeCommand<UndoLastCommitCommandArguments>
            {
                CommandType = NativeMessageType.UndoLastCommit,
                CommandUniqueId = "submit",
                Arguments = new()
                {
                    RepositoryId = entry.Id,
                    ExpectedHeadHash = review.Hash, ExpectedHeadReference = review.HeadReference,
                },
            });

        var review = await Read();
        Assert.Equal("refs/heads/main", review.HeadReference);
        File.WriteAllText(alternate, original);
        File.WriteAllText(head, "ref: refs/heads/backup\n");
        var rejected = await Submit(review);
        Assert.False(rejected.IsSuccess);
        Assert.Equal("submit", rejected.CommandUniqueId);
        Assert.Contains("branch changed", rejected.ErrorMessage);
        Assert.Equal(original, File.ReadAllText(main));
        Assert.Equal(original, File.ReadAllText(alternate));
        Assert.Equal(index, File.ReadAllBytes(Path.Combine(git, "index")));
        Assert.Equal("main", File.ReadAllText(Path.Combine(repo.Path, "shared.txt")));
        var updated = await Read();
        Assert.Equal("refs/heads/backup", updated.HeadReference);
        Assert.Equal(review.Hash, updated.Hash);
        var retry = await Submit(updated);
        Assert.True(retry.IsSuccess, retry.ErrorMessage);
        Assert.Equal(original, File.ReadAllText(main));
        Assert.NotEqual(original, File.ReadAllText(alternate));
        if (amend) Assert.Equal("Reworded", (await Read()).Title);
        else Assert.Equal(review.FirstParentHash, await repo.GetHeadHashAsync());
    }
}
