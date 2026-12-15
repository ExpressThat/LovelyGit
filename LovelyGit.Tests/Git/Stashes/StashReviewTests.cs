using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.Stashes;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.WorkingTree;

namespace LovelyGit.Tests.Git.Stashes;

public sealed class StashReviewTests
{
    [Theory]
    [InlineData(StashAction.Apply)]
    [InlineData(StashAction.Pop)]
    [InlineData(StashAction.Branch)]
    [InlineData(StashAction.Drop)]
    public async Task NewerStashCannotReceiveAnActionIntendedForThePreviousTop(StashAction action)
    {
        var (folder, history) = StashHistoryFixture.History.CreateCopy("lovelygit-stash-renumbered-");
        try
        {
            var root = folder.FullName;
            var before = StashHistoryFixture.Snapshot(root);
            var error = await Record.ExceptionAsync(() =>
                RunAsync(root, action, "stash@{0}", history.Original));

            Assert.Equal(before, StashHistoryFixture.Snapshot(root));
            Assert.IsType<StashSelectionChangedException>(error);
            Assert.Contains("stash list changed", error.Message);
            var entries = await StashCommandResolver.TryReadStashesAsync(TestCheckout.At(root));
            Assert.Equal([history.Newest, history.Original], entries!.Select(item => item.CommitHash));
        }
        finally
        {
            RepositoryTemplateLifetime.DeleteDirectory(folder);
        }
    }

    [Fact]
    public async Task ReselectingRenumberedStashDeletesOnlyTheReviewedCommit()
    {
        var (folder, history) = StashHistoryFixture.History.CreateCopy("lovelygit-stash-reselect-");
        try
        {
            await RunAsync(folder.FullName, StashAction.Drop, "stash@{1}", history.Original);

            var entries = await StashCommandResolver.TryReadStashesAsync(TestCheckout.At(folder.FullName));
            Assert.Equal(history.Newest, Assert.Single(entries!).CommitHash);
            Assert.Equal("base", File.ReadAllText(Path.Combine(folder.FullName, "tracked.txt")));
        }
        finally
        {
            RepositoryTemplateLifetime.DeleteDirectory(folder);
        }
    }

    [Theory]
    [InlineData("stash@{0}", null)]
    [InlineData("stash@{0}", "bad")]
    [InlineData("stash@{2}", "use-newest")]
    [InlineData("stash@{99999999999}", "use-newest")]
    public async Task UnreviewedAndOutOfRangeSelectorsCannotDropAnything(string selector, string? expected)
    {
        var (folder, history) = StashHistoryFixture.History.CreateCopy("lovelygit-stash-invalid-");
        try
        {
            var before = StashHistoryFixture.Snapshot(folder.FullName);
            var hash = expected == "use-newest" ? history.Newest : expected;
            await Assert.ThrowsAsync<StashSelectionChangedException>(() =>
                RunAsync(folder.FullName, StashAction.Drop, selector, hash));

            Assert.Equal(before, StashHistoryFixture.Snapshot(folder.FullName));
        }
        finally
        {
            RepositoryTemplateLifetime.DeleteDirectory(folder);
        }
    }

    [Fact]
    public async Task CancellationAndMissingLogPreserveBranchIndexAndSavedWork()
    {
        var (folder, history) = StashHistoryFixture.History.CreateCopy("lovelygit-stash-missing-");
        try
        {
            var root = folder.FullName;
            var before = StashHistoryFixture.Snapshot(root);
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                RunAsync(root, StashAction.Pop, "stash@{0}", history.Newest, new CancellationToken(true)));
            Assert.Equal(before, StashHistoryFixture.Snapshot(root));

            var log = Path.Combine(root, ".git", "logs", "refs", "stash");
            File.Move(log, log + ".saved");
            await Assert.ThrowsAsync<StashSelectionChangedException>(() =>
                RunAsync(root, StashAction.Pop, "stash@{0}", history.Newest));
            Assert.False(File.Exists(log));
            File.Move(log + ".saved", log);
            Assert.Equal(before, StashHistoryFixture.Snapshot(root));
        }
        finally
        {
            RepositoryTemplateLifetime.DeleteDirectory(folder);
        }
    }

    [Fact]
    public async Task OverlappingDeletesNeverConsumeTheStashThatMovesIntoTheSameSlot()
    {
        var (folder, history) = StashHistoryFixture.History.CreateCopy("lovelygit-stash-overlap-");
        try
        {
            var root = folder.FullName;
            var service = new GitStashCommandService(new GitOperationService(new GitCliService()));
            Task<Exception?> DeleteAsync(string hash) => Record.ExceptionAsync(() =>
                service.DropStashAsync(TestCheckout.At(root), "stash@{0}", CancellationToken.None, hash));

            var outcomes = await Task.WhenAll(DeleteAsync(history.Newest), DeleteAsync(history.Newest));

            Assert.Single(outcomes, error => error == null);
            var rejected = Assert.Single(outcomes, error => error != null);
            Assert.IsAssignableFrom<InvalidOperationException>(rejected);
            // Depending on scheduling, the duplicate arrives during Git or just after renumbering.
            Assert.True(rejected is StashSelectionChangedException ||
                rejected.Message.Contains("Another stash operation", StringComparison.Ordinal), rejected.Message);
            var entries = await StashCommandResolver.TryReadStashesAsync(TestCheckout.At(root));
            Assert.Equal(history.Original, Assert.Single(entries!).CommitHash);
            Assert.Equal("base", File.ReadAllText(Path.Combine(root, "tracked.txt")));

            Assert.Null(await DeleteAsync(history.Original));
            Assert.Empty((await StashCommandResolver.TryReadStashesAsync(TestCheckout.At(root)))!);
        }
        finally
        {
            RepositoryTemplateLifetime.DeleteDirectory(folder);
        }
    }

    private static Task RunAsync(string root, StashAction action, string selector, string? expected,
        CancellationToken token = default)
    {
        var service = new GitStashCommandService(new GitOperationService(new GitCliService()));
        return action == StashAction.Branch
            ? service.BranchFromStashAsync(TestCheckout.At(root), selector, "recovered", token, expected)
            : service.ExecuteAsync(TestCheckout.At(root), action, selector, null, false, true, false, null, token, expected);
    }
}
