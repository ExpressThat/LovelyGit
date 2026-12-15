using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.Stashes;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.WorkingTree;

namespace LovelyGit.Tests.Git.Stashes;

public sealed class StashCleanupTests
{
    [Theory]
    [InlineData(StashAction.Pop, false)]
    [InlineData(StashAction.Branch, false)]
    [InlineData(StashAction.Pop, true)]
    public async Task InterruptedCleanupKeepsAppliedWorkAndSkipsAutomaticDrop(StashAction action, bool cancel)
    {
        var (folder, history) = StashHistoryFixture.History.CreateCopy("lovelygit-stash-cleanup-");
        try
        {
            var root = folder.FullName;
            var git = new GitCliService();
            var service = new GitStashCommandService(new GitOperationService(git));
            var file = Path.Combine(root, "tracked.txt");
            var interrupted = false;
            using var cancellation = new CancellationTokenSource();
            var token = cancellation.Token;
            var checkout = TestCheckout.At(root);
            ResolveSavedCheckout resolve = async ct =>
            {
                if (!interrupted && File.ReadAllText(file) == "newer")
                {
                    interrupted = true;
                    if (cancel)
                        cancellation.Cancel();
                    else
                        await git.ExecuteBufferedAsync(["stash", "store", "-m", "concurrent", history.Original], root);
                }
                return await checkout(ct);
            };

            var error = await Record.ExceptionAsync(() => action == StashAction.Pop
                ? service.PopStashAsync(resolve, "stash", token, history.Newest)
                : service.BranchFromStashAsync(resolve, "stash@{0}", "recovered", token, history.Newest));

            Assert.True(interrupted);
            Assert.Equal("newer", File.ReadAllText(file));
            var branch = action == StashAction.Branch ? "recovered" : "main";
            Assert.Equal($"ref: refs/heads/{branch}", File.ReadAllText(Path.Combine(root, ".git", "HEAD")).Trim());
            var entries = await StashCommandResolver.TryReadStashesAsync(checkout);
            string[] expected = cancel
                ? [history.Newest, history.Original]
                : [history.Original, history.Newest, history.Original];
            Assert.Equal(expected, entries!.Select(item => item.CommitHash));
            Assert.Contains("already applied", Assert.IsType<InvalidOperationException>(error).Message);

            await service.DropStashAsync(checkout, cancel ? "stash@{0}" : "stash@{1}", default, history.Newest);
            var remaining = await StashCommandResolver.TryReadStashesAsync(checkout);
            Assert.Equal(expected.Length - 1, remaining!.Count);
            Assert.All(remaining, entry => Assert.Equal(history.Original, entry.CommitHash));
            Assert.Equal("newer", File.ReadAllText(file));
        }
        finally
        {
            RepositoryTemplateLifetime.DeleteDirectory(folder);
        }
    }

    [Fact]
    public async Task LockedStashRefReportsPartialCompletionAndAllowsCleanupAfterUnlock()
    {
        var (folder, history) = StashHistoryFixture.History.CreateCopy("lovelygit-stash-lock-");
        try
        {
            var root = folder.FullName;
            var checkout = TestCheckout.At(root);
            var service = new GitStashCommandService(new GitOperationService(new GitCliService()));
            var file = Path.Combine(root, "tracked.txt");
            var lockFile = Path.Combine(root, ".git", "refs", "stash.lock");
            File.WriteAllText(lockFile, "busy");
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                service.PopStashAsync(checkout, "stash", default, history.Newest));

            Assert.Contains("already applied", error.Message);
            Assert.IsType<GitOperationException>(error.InnerException);
            Assert.Equal("newer", File.ReadAllText(file));
            Assert.Equal("busy", File.ReadAllText(lockFile));
            var entries = await StashCommandResolver.TryReadStashesAsync(checkout);
            Assert.Equal([history.Newest, history.Original], entries!.Select(item => item.CommitHash));

            File.Delete(lockFile);
            await service.DropStashAsync(checkout, "stash", default, history.Newest);
            var remaining = await StashCommandResolver.TryReadStashesAsync(checkout);
            Assert.Equal(history.Original, Assert.Single(remaining!).CommitHash);
            Assert.Equal("newer", File.ReadAllText(file));
        }
        finally
        {
            RepositoryTemplateLifetime.DeleteDirectory(folder);
        }
    }

    [Fact]
    public async Task FailedPopPreservesLocalEditsAndStashUntilRetry()
    {
        var (folder, history) = StashHistoryFixture.History.CreateCopy("lovelygit-stash-dirty-");
        try
        {
            var root = folder.FullName;
            var checkout = TestCheckout.At(root);
            var service = new GitStashCommandService(new GitOperationService(new GitCliService()));
            var file = Path.Combine(root, "tracked.txt");
            File.WriteAllText(file, "local edits");
            var error = await Assert.ThrowsAsync<GitOperationException>(() =>
                service.PopStashAsync(checkout, "stash", default, history.Newest));
            Assert.Contains("Resolve any conflicts", error.Message);
            Assert.Equal("local edits", File.ReadAllText(file));
            var entries = await StashCommandResolver.TryReadStashesAsync(checkout);
            Assert.Equal([history.Newest, history.Original], entries!.Select(item => item.CommitHash));

            File.WriteAllText(file, "base");
            await service.PopStashAsync(checkout, "stash", default, history.Newest);
            Assert.Equal("newer", File.ReadAllText(file));
            var remaining = await StashCommandResolver.TryReadStashesAsync(checkout);
            Assert.Equal(history.Original, Assert.Single(remaining!).CommitHash);
        }
        finally
        {
            RepositoryTemplateLifetime.DeleteDirectory(folder);
        }
    }

    [Fact]
    public async Task UntrackedOnlyWithoutIncludeDoesNotReportASuccessfulSave()
    {
        var (folder, _) = StashHistoryFixture.History.CreateCopy("lovelygit-stash-empty-");
        try
        {
            var root = folder.FullName;
            var checkout = TestCheckout.At(root);
            var service = new GitStashCommandService(new GitOperationService(new GitCliService()));
            var file = Path.Combine(root, "notes");
            File.WriteAllText(file, "unsaved");
            var log = Path.Combine(root, ".git", "logs", "refs", "stash");
            var before = File.ReadAllText(log);
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                service.StashChangesAsync(checkout, "backup", false, default));

            Assert.Contains("Could not verify a new stash", error.Message);
            Assert.Equal("unsaved", File.ReadAllText(file));
            Assert.Equal(before, File.ReadAllText(log));
            await service.StashChangesAsync(checkout, "backup", true, default);
            Assert.False(File.Exists(file));
            Assert.Equal(3, (await StashCommandResolver.TryReadStashesAsync(checkout))!.Count);
        }
        finally
        {
            RepositoryTemplateLifetime.DeleteDirectory(folder);
        }
    }
}
