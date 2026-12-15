using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using ExpressThat.LovelyGit.Services.NativeMessaging;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.WorkingTree;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;

namespace LovelyGit.Tests.Data;

[Collection(PerformanceTestCollection.Name)]
public sealed class CommitTabBoundaryTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CommitFromRemovedOrInvalidTabReturnsCorrelatedFailure(bool missing)
    {
        using var fixture = new KnownRepositoryFixture();
        var resolver = new CommitStagedChangesCommandResolver(
            fixture.Repositories, new WorkingTreeIndexService(new GitCliService()));
        var command = new NativeCommand<CommitStagedChangesCommandArguments>
        {
            CommandType = NativeMessageType.CommitStagedChanges,
            CommandUniqueId = "commit-removed-tab",
            Arguments = new CommitStagedChangesCommandArguments
            {
                RepositoryId = missing ? Guid.NewGuid() : Guid.Empty,
                Title = "Pending",
                Amend = true,
                ExpectedHeadHash = new string('a', 40),
            },
        };

        var response = await resolver.Resolve(command);

        Assert.False(response.IsSuccess);
        Assert.Equal(command.CommandUniqueId, response.CommandUniqueId);
        Assert.Equal(command.CommandType, response.CommandType);
        Assert.Contains(missing ? "no longer in your saved list" : "RepositoryId is required", response.ErrorMessage);
        Assert.Empty(await fixture.Repositories.GetAllAsync());
        Assert.Empty(Directory.GetFileSystemEntries(fixture.RepositoryPath));
    }
}
