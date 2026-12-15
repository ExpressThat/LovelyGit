using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.Worktrees;
using ExpressThat.LovelyGit.Services.NativeMessaging;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.WorkingTree;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;
using ExpressThat.LovelyGit.Services.Platform;

namespace LovelyGit.Tests.Data;

[Collection(PerformanceTestCollection.Name)]
public sealed class WorktreeRemovalBoundaryTests
{
    [Fact]
    public async Task RemovedSourceTabReturnsCorrelatedFailure()
    {
        using var fixture = new KnownRepositoryFixture();
        var resolver = new ManageWorktreeCommandResolver(
            fixture.Repositories,
            new RepositoryRevealService(),
            new RepositoryTerminalService(),
            new GitWorktreeCommandService(new GitOperationService(new GitCliService())));
        var command = new NativeCommand<ManageWorktreeCommandArguments>
        {
            CommandType = NativeMessageType.ManageWorktree,
            CommandUniqueId = "closed-source",
            Arguments = new ManageWorktreeCommandArguments
            {
                RepositoryId = Guid.NewGuid(),
                WorktreePath = fixture.RepositoryPath,
                Action = WorktreeMutationAction.Remove,
                Force = true,
            },
        };

        var result = await resolver.Resolve(command);

        Assert.False(result.IsSuccess);
        Assert.Equal(command.CommandUniqueId, result.CommandUniqueId);
        Assert.Equal(command.CommandType, result.CommandType);
        Assert.Contains("no longer in your saved list", result.ErrorMessage);
        Assert.True(Directory.Exists(fixture.RepositoryPath));
        Assert.Empty(await fixture.Repositories.GetAllAsync());
    }
}
