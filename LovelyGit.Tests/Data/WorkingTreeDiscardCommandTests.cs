using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using ExpressThat.LovelyGit.Services.Git.WorkingTree.Models;
using ExpressThat.LovelyGit.Services.NativeMessaging;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.WorkingTree;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;
using LovelyGit.Tests.Git;

namespace LovelyGit.Tests.Data;

[Collection(PerformanceTestCollection.Name)]
public sealed class WorkingTreeDiscardCommandTests
{
    [Fact]
    public async Task RemovedTabAndMissingOrStaleReviewsFailWithoutDeletingTheFile()
    {
        using var fixture = new KnownRepositoryFixture();
        var root = fixture.RepositoryPath;
        InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(root));
        var repository = await fixture.Repositories.RegisterAsync(root);
        var file = Path.Combine(root, "draft.txt");
        File.WriteAllText(file, "new");
        var resolver = new DiscardWorkingTreeChangesCommandResolver(
            fixture.Repositories, new WorkingTreeIndexService(new GitCliService()));
        var arguments = new DiscardWorkingTreeChangesCommandArguments
        {
            RepositoryId = repository.Id,
            Files = [new() { Path = "draft.txt", Group = WorkingTreeChangeGroup.Untracked }],
        };

        Task<CommandResponseBase> Execute(NativeMessageType type) =>
            resolver.Resolve(new NativeCommand<DiscardWorkingTreeChangesCommandArguments>
            {
                CommandType = type,
                CommandUniqueId = "request",
                Arguments = arguments,
            });

        var missing = await Execute(NativeMessageType.DiscardWorkingTreeChanges);
        Assert.False(missing.IsSuccess);
        Assert.Contains("Review", missing.ErrorMessage);
        Assert.Equal("new", File.ReadAllText(file));

        var preview = Assert.IsType<CommandResponse<DiscardReviewResponse>>(
            await Execute(NativeMessageType.ReviewWorkingTreeDiscard));
        Assert.True(preview.IsSuccess);
        arguments.ExpectedReview = Assert.IsType<DiscardReviewResponse>(preview.Result).Review;
        Assert.Equal("new", File.ReadAllText(file));

        File.WriteAllText(file, "updated");
        var stale = await Execute(NativeMessageType.DiscardWorkingTreeChanges);
        Assert.False(stale.IsSuccess);
        Assert.Contains("changed", stale.ErrorMessage);
        Assert.Equal("updated", File.ReadAllText(file));

        var retry = Assert.IsType<CommandResponse<DiscardReviewResponse>>(
            await Execute(NativeMessageType.ReviewWorkingTreeDiscard));
        arguments.ExpectedReview = Assert.IsType<DiscardReviewResponse>(retry.Result).Review;
        var completed = Assert.IsType<CommandResponse<EmptyCommandArguments>>(
            await Execute(NativeMessageType.DiscardWorkingTreeChanges));
        Assert.True(completed.IsSuccess);
        Assert.NotNull(completed.Result);
        Assert.False(File.Exists(file));

        File.WriteAllText(file, "updated");
        await fixture.Repositories.RemoveAsync(repository.Id);
        foreach (var command in new[] { NativeMessageType.ReviewWorkingTreeDiscard, NativeMessageType.DiscardWorkingTreeChanges })
        {
            var removed = await Execute(command);
            Assert.False(removed.IsSuccess);
            Assert.Contains("no longer in your saved list", removed.ErrorMessage);
            Assert.Equal("updated", File.ReadAllText(file));
        }
    }
}
