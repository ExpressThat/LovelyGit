using ExpressThat.LovelyGit.Services.Data.Models;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.Stashes;
using ExpressThat.LovelyGit.Services.NativeMessaging;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.WorkingTree;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;

namespace LovelyGit.Tests.Data;

[Collection(PerformanceTestCollection.Name)]
public sealed class StashTabBoundaryTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RemovedOrInvalidTabReturnsCorrelatedFailure(bool missing)
    {
        using var fixture = new KnownRepositoryFixture();
        var command = Command(missing ? Guid.NewGuid() : Guid.Empty, StashAction.Drop);

        var response = await Resolver(fixture).Resolve(command);

        Assert.False(response.IsSuccess);
        Assert.Equal(command.CommandUniqueId, response.CommandUniqueId);
        Assert.Equal(command.CommandType, response.CommandType);
        Assert.Contains(missing ? "no longer in your saved list" : "RepositoryId is required", response.ErrorMessage);
        Assert.Empty(await fixture.Repositories.GetAllAsync());
        Assert.Empty(Directory.GetFileSystemEntries(fixture.RepositoryPath));
    }

    [Theory]
    [InlineData(StashAction.Drop)]
    [InlineData(StashAction.Branch)]
    public async Task MissingStashSignalsReselectionAndOfflineFolderReturnsFailure(StashAction action)
    {
        using var fixture = new KnownRepositoryFixture();
        var repo = await fixture.Repositories.AddAsync(new KnownGitRepository
        {
            Id = Guid.NewGuid(),
            Name = "Review",
            Path = fixture.RepositoryPath,
        });
        var git = Directory.CreateDirectory(Path.Combine(fixture.RepositoryPath, ".git"));
        var command = Command(repo.Id, action);
        var resolver = Resolver(fixture);
        var stale = await resolver.Resolve(command);

        Assert.Equal(command.CommandUniqueId, stale.CommandUniqueId);
        Assert.Equal(command.CommandType, stale.CommandType);
        var response = Assert.IsType<CommandResponse<StashCommandResponse>>(stale);
        Assert.True(response.IsSuccess);
        Assert.True(response.Result!.SelectionChanged);
        Assert.Null(response.Result.Stashes);
        Assert.Empty(git.EnumerateFileSystemInfos());

        var offline = Path.Combine(fixture.RootPath, "offline");
        Directory.Move(fixture.RepositoryPath, offline);
        var unavailable = await resolver.Resolve(command);
        Assert.False(unavailable.IsSuccess);
        Assert.False(string.IsNullOrWhiteSpace(unavailable.ErrorMessage));
        Assert.Equal(command.CommandUniqueId, unavailable.CommandUniqueId);
        Assert.False(Directory.Exists(fixture.RepositoryPath));
        Assert.Empty(Directory.GetFileSystemEntries(Path.Combine(offline, ".git")));
        Assert.Equal(repo, Assert.Single(await fixture.Repositories.GetAllAsync()));
    }

    private static StashCommandResolver Resolver(KnownRepositoryFixture fixture) =>
        new(new GitStashCommandService(new GitOperationService(new GitCliService())), fixture.Repositories);

    private static NativeCommand<StashCommandArguments> Command(Guid id, StashAction action) =>
        new()
        {
            CommandType = NativeMessageType.ManageStash,
            CommandUniqueId = "stash-review",
            Arguments = new StashCommandArguments
            {
                RepositoryId = id,
                Action = action,
                Selector = "stash@{0}",
                ExpectedCommitHash = new string('a', 40),
                BranchName = "recover",
            },
        };
}
