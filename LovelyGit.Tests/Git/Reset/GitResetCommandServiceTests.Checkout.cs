using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using ExpressThat.LovelyGit.Services.Git.WorkingTree.Models;
using ExpressThat.LovelyGit.Services.NativeMessaging;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.Reset;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.WorkingTree;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;
using LovelyGit.Tests.Data;

namespace LovelyGit.Tests.Git.Reset;

public sealed partial class GitResetCommandServiceTests
{
    [Collection(SavedCheckoutCollection.Name)]
    public sealed partial class SavedCheckoutTests
    {
        [Theory]
        [InlineData(NativeMessageType.ResetCurrentBranchToCommit)]
        [InlineData(NativeMessageType.UndoLastCommit)]
        [InlineData(NativeMessageType.DiscardWorkingTreeChanges)]
        public async Task CannotChangeFilesOrMoveHeadDuringCommitAndCanRetry(NativeMessageType action)
        {
            using var repository = TemporaryGitRepository.Create();
            using var fixture = new KnownRepositoryFixture();
            var store = fixture.Repositories;
            var root = repository.Path;
            var saved = await store.RegisterAsync(root);
            var file = Path.Combine(root, "file.txt");
            var extra = Path.Combine(root, "extra.txt");
            var index = Path.Combine(root, ".git", "index");
            File.WriteAllText(file, "edit");
            File.WriteAllText(extra, "new");
            var before = File.ReadAllBytes(index);
            var discard = new DiscardWorkingTreeChangesCommandResolver(
                store, new WorkingTreeIndexService(new GitCliService()));
            var selection = new DiscardWorkingTreeChangesCommandArguments
            {
                RepositoryId = saved.Id,
                Files =
                [
                    new() { Path = "file.txt", Group = WorkingTreeChangeGroup.Unstaged },
                    new() { Path = "extra.txt", Group = WorkingTreeChangeGroup.Untracked },
                ],
            };
            if (action == NativeMessageType.DiscardWorkingTreeChanges)
            {
                var review = Assert.IsType<CommandResponse<DiscardReviewResponse>>(await discard.Resolve(
                    new NativeCommand<DiscardWorkingTreeChangesCommandArguments>
                    {
                        CommandUniqueId = "review",
                        CommandType = NativeMessageType.ReviewWorkingTreeDiscard,
                        Arguments = selection,
                    }));
                selection.ExpectedReview = Assert.IsType<DiscardReviewResponse>(review.Result).Review;
            }

            Task<CommandResponseBase> Run() => action switch
            {
                NativeMessageType.ResetCurrentBranchToCommit =>
                    new ResetCurrentBranchToCommitCommandResolver(store, repository.Service).Resolve(
                        new NativeCommand<ResetCurrentBranchToCommitCommandArguments>
                        {
                            CommandUniqueId = "reset",
                            CommandType = action,
                            Arguments = new()
                            {
                                RepositoryId = saved.Id,
                                CommitHash = repository.FirstCommitHash,
                                ResetMode = GitResetMode.Hard,
                            },
                        }),
                NativeMessageType.UndoLastCommit =>
                    new UndoLastCommitCommandResolver(store,
                        new UndoLastCommitService(new HeadCommitMessageService(), repository.Service)).Resolve(
                        new NativeCommand<UndoLastCommitCommandArguments>
                        {
                            CommandUniqueId = "undo",
                            CommandType = action,
                            Arguments = new()
                            {
                                RepositoryId = saved.Id,
                                ExpectedHeadHash = repository.SecondCommitHash,
                                ExpectedHeadReference = "refs/heads/main",
                            },
                        }),
                _ => discard.Resolve(new NativeCommand<DiscardWorkingTreeChangesCommandArguments>
                {
                    CommandUniqueId = "discard",
                    CommandType = action,
                    Arguments = selection,
                }),
            };

            await store.CommitAsync(saved.Id, async _ =>
            {
                var blocked = await Run();
                Assert.False(blocked.IsSuccess);
                Assert.Contains("already running", blocked.ErrorMessage);
                Assert.Equal(repository.SecondCommitHash, repository.HeadHash);
                Assert.Equal(before, File.ReadAllBytes(index));
                Assert.Equal("edit", File.ReadAllText(file));
                Assert.Equal("new", File.ReadAllText(extra));
            });

            var retry = await Run();
            Assert.True(retry.IsSuccess, retry.ErrorMessage);
            var discarded = action == NativeMessageType.DiscardWorkingTreeChanges;
            Assert.Equal(discarded ? repository.SecondCommitHash : repository.FirstCommitHash, repository.HeadHash);
            Assert.Equal(action switch
            {
                NativeMessageType.UndoLastCommit => "edit",
                NativeMessageType.ResetCurrentBranchToCommit => "before",
                _ => "after",
            }, File.ReadAllText(file));
            Assert.Equal(!discarded, File.Exists(extra));
            if (action == NativeMessageType.UndoLastCommit)
            {
                Assert.Equal(before, File.ReadAllBytes(index));
                var result = Assert.IsType<CommandResponse<HeadCommitMessageResponse>>(retry);
                Assert.Equal(repository.SecondCommitHash, result.Result?.Hash);
            }
            await store.RemoveAsync(saved.Id);
            var removed = await Run();
            Assert.False(removed.IsSuccess);
            Assert.Contains("no longer in your saved list", removed.ErrorMessage);
            Assert.Equal(discarded ? repository.SecondCommitHash : repository.FirstCommitHash, repository.HeadHash);
        }
    }
}
