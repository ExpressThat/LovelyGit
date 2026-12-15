using ExpressThat.LovelyGit.Services.Data.Models;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.Stashes;
using ExpressThat.LovelyGit.Services.NativeMessaging;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.WorkingTree;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;
using LovelyGit.Tests.Git;
using LovelyGit.Tests.Git.Stashes;

namespace LovelyGit.Tests.Data;

[Collection(SavedCheckoutCollection.Name)]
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
        InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(fixture.RepositoryPath));
        var before = GitFiles(fixture.RepositoryPath);
        var command = Command(repo.Id, action);
        var resolver = Resolver(fixture);
        var stale = await resolver.Resolve(command);

        Assert.Equal(command.CommandUniqueId, stale.CommandUniqueId);
        Assert.Equal(command.CommandType, stale.CommandType);
        var response = Assert.IsType<CommandResponse<StashCommandResponse>>(stale);
        Assert.True(response.IsSuccess);
        Assert.True(response.Result!.SelectionChanged);
        Assert.Null(response.Result.Stashes);
        Assert.Equal(before, GitFiles(fixture.RepositoryPath));

        var offline = Path.Combine(fixture.RootPath, "offline");
        Directory.Move(fixture.RepositoryPath, offline);
        var unavailable = await resolver.Resolve(command);
        Assert.False(unavailable.IsSuccess);
        Assert.False(string.IsNullOrWhiteSpace(unavailable.ErrorMessage));
        Assert.Equal(command.CommandUniqueId, unavailable.CommandUniqueId);
        Assert.False(Directory.Exists(fixture.RepositoryPath));
        Assert.Equal(before, GitFiles(offline));
        Assert.Equal(repo, Assert.Single(await fixture.Repositories.GetAllAsync()));
    }

    [Theory]
    [InlineData(StashAction.Create)]
    [InlineData(StashAction.Apply)]
    [InlineData(StashAction.Pop)]
    [InlineData(StashAction.Branch)]
    [InlineData(StashAction.Drop)]
    public async Task BusyCheckoutPreservesFilesIndexBranchesAndStashesUntilRetry(StashAction action)
    {
        using var fixture = new KnownRepositoryFixture();
        var root = fixture.RepositoryPath;
        var history = StashHistoryFixture.History.CopyInto(new DirectoryInfo(root));
        var repo = await fixture.Repositories.RegisterAsync(root);
        var command = Command(repo.Id, action, history.Newest);
        var resolver = Resolver(fixture);
        var file = Path.Combine(root, "tracked.txt");
        if (action == StashAction.Create) File.WriteAllText(file, "pending edit");
        var before = StashHistoryFixture.Snapshot(root);

        await fixture.Repositories.CommitAsync(repo.Id, async _ =>
        {
            var response = await resolver.Resolve(command);
            Assert.Equal(command.CommandUniqueId, response.CommandUniqueId);
            Assert.Equal(command.CommandType, response.CommandType);
            Assert.Equal(before, StashHistoryFixture.Snapshot(root));
            Assert.False(response.IsSuccess);
            Assert.Contains("already running", response.ErrorMessage);
        });

        var result = Assert.IsType<CommandResponse<StashCommandResponse>>(await resolver.Resolve(command));
        Assert.True(result.IsSuccess);
        Assert.False(result.Result!.SelectionChanged);
        var entries = result.Result.Stashes!;
        Assert.Equal(action switch
        {
            StashAction.Create => 3,
            StashAction.Apply => 2,
            _ => 1,
        }, entries.Count);
        Assert.Equal(history.Original, entries[^1].CommitHash);
        Assert.Equal(action is StashAction.Drop or StashAction.Create ? "base" : "newer", File.ReadAllText(file));
        Assert.Equal(action == StashAction.Branch, File.Exists(Path.Combine(root, ".git", "refs", "heads", "recovered")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SameStashesInReplacementCheckoutAreNeverTouched(bool afterApply)
    {
        using var fixture = new KnownRepositoryFixture();
        var root = fixture.RepositoryPath;
        var original = Path.Combine(fixture.RootPath, "original");
        var history = StashHistoryFixture.History.CopyInto(new DirectoryInfo(root));
        var repo = await fixture.Repositories.RegisterAsync(root);
        var service = new GitStashCommandService(new GitOperationService(new GitCliService()));
        string[]? replacement = null;
        var checks = 0;

        var error = await Assert.ThrowsAnyAsync<InvalidOperationException>(() =>
            fixture.Repositories.WithVerifiedCheckoutAsync(repo.Id, resolve =>
            {
                ResolveSavedCheckout swap = token =>
                {
                    if (++checks == (afterApply ? 3 : 2))
                    {
                        Directory.Move(root, original);
                        StashHistoryFixture.History.CopyInto(Directory.CreateDirectory(root));
                        replacement = StashHistoryFixture.Snapshot(root);
                    }
                    return resolve(token);
                };
                return service.PopStashAsync(swap, "stash", default, history.Newest);
            }));

        if (afterApply) Assert.IsType<StashCleanupException>(error);
        else Assert.IsType<InvalidOperationException>(error);
        Assert.Contains("different checkout", error.Message);
        Assert.Equal(afterApply, error.Message.Contains("already applied", StringComparison.Ordinal));
        Assert.NotNull(replacement);
        Assert.Equal(replacement, StashHistoryFixture.Snapshot(root));
        Assert.Equal(afterApply ? "newer" : "base", File.ReadAllText(Path.Combine(original, "tracked.txt")));
        var saved = await StashCommandResolver.TryReadStashesAsync(TestCheckout.At(original));
        Assert.Equal([history.Newest, history.Original], saved!.Select(item => item.CommitHash));

        Directory.Move(root, Path.Combine(fixture.RootPath, "replacement"));
        Directory.Move(original, root);
        await fixture.Repositories.WithVerifiedCheckoutAsync(repo.Id, resolve =>
            service.DropStashAsync(resolve, "stash", default, history.Newest));
        var remaining = await StashCommandResolver.TryReadStashesAsync(TestCheckout.At(root));
        Assert.Equal(history.Original, Assert.Single(remaining!).CommitHash);
    }

    [Fact]
    public async Task IncompleteGitFolderCannotMasqueradeAsAnEmptyStashList()
    {
        using var fixture = new KnownRepositoryFixture();
        var root = fixture.RepositoryPath;
        var git = Directory.CreateDirectory(Path.Combine(root, ".git"));
        var repo = await fixture.Repositories.AddAsync(new KnownGitRepository
        {
            Id = Guid.NewGuid(),
            Name = "Incomplete",
            Path = root,
        });
        var command = Command(repo.Id, StashAction.Pop);

        var response = await Resolver(fixture).Resolve(command);
        Assert.False(response.IsSuccess);
        Assert.Equal(command.CommandUniqueId, response.CommandUniqueId);
        Assert.False(string.IsNullOrWhiteSpace(response.ErrorMessage));
        Assert.Empty(git.EnumerateFileSystemInfos());
    }

    [Theory]
    [InlineData(StashAction.Pop)]
    [InlineData(StashAction.Branch)]
    public async Task CleanupFailureReportsAppliedWorkWithoutOfferingStaleEntries(StashAction action)
    {
        using var fixture = new KnownRepositoryFixture();
        var root = fixture.RepositoryPath;
        var history = StashHistoryFixture.History.CopyInto(new DirectoryInfo(root));
        var repo = await fixture.Repositories.RegisterAsync(root);
        var command = Command(repo.Id, action, history.Newest);
        var resolver = Resolver(fixture);
        var lockFile = Path.Combine(root, ".git", "refs", "stash.lock");
        File.WriteAllText(lockFile, "busy");

        var response = await resolver.Resolve(command);

        Assert.Equal("newer", File.ReadAllText(Path.Combine(root, "tracked.txt")));
        Assert.Equal("busy", File.ReadAllText(lockFile));
        Assert.Equal(command.CommandUniqueId, response.CommandUniqueId);
        Assert.Equal(command.CommandType, response.CommandType);
        Assert.True(response.IsSuccess, response.ErrorMessage);
        var result = Assert.IsType<CommandResponse<StashCommandResponse>>(response).Result!;
        Assert.False(result.SelectionChanged);
        Assert.Null(result.Stashes);
        Assert.Contains("already applied", result.AppliedWarning);
        if (action == StashAction.Branch) Assert.Contains("recovered", result.AppliedWarning);

        File.Delete(lockFile);
        var cleanup = await resolver.Resolve(Command(repo.Id, StashAction.Drop, history.Newest));
        var refreshed = Assert.IsType<CommandResponse<StashCommandResponse>>(cleanup).Result!;
        Assert.Null(refreshed.AppliedWarning);
        Assert.Equal(history.Original, Assert.Single(refreshed.Stashes!).CommitHash);
        Assert.Equal("newer", File.ReadAllText(Path.Combine(root, "tracked.txt")));
    }

    private static string[] GitFiles(string root) =>
        Directory.EnumerateFiles(Path.Combine(root, ".git"), "*", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(root, path) + ":" + Convert.ToHexString(File.ReadAllBytes(path)))
            .Order().ToArray();

    private static StashCommandResolver Resolver(KnownRepositoryFixture fixture) =>
        new(new GitStashCommandService(new GitOperationService(new GitCliService())), fixture.Repositories);

    private static NativeCommand<StashCommandArguments> Command(Guid id, StashAction action, string? hash = null) =>
        new()
        {
            CommandType = NativeMessageType.ManageStash,
            CommandUniqueId = "stash-review",
            Arguments = new StashCommandArguments
            {
                RepositoryId = id,
                Action = action,
                Selector = "stash@{0}",
                ExpectedCommitHash = hash ?? new string('a', 40),
                BranchName = "recovered",
            },
        };
}
