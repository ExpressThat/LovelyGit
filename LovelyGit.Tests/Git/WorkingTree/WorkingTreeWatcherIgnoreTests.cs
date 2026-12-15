using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using Handling = ExpressThat.LovelyGit.Services.Git.WorkingTree.WorkingTreeWatcherService.PathHandling;

namespace LovelyGit.Tests.Git.WorkingTree;

public sealed class WorkingTreeWatcherIgnoreTests
{
    [Fact]
    public async Task NewlyCreatedAndRemovedNestedRulesInvalidateParentDecisions()
    {
        using var root = TemporaryDirectory.Create("lovelygit-ignore-events-");
        var repo = WorkingTreeLocationTests.CreateRepository(root.Path, "checkout");
        var parent = Directory.CreateDirectory(Path.Combine(repo, "src"));
        var path = Path.Combine(parent.FullName, "note.txt");
        var rules = Path.Combine(parent.FullName, ".gitignore");
        var messages = new WorkingTreeLocationTests.Changes();
        using var watcher = new WorkingTreeWatcherService(messages, null!);
        await watcher.SwitchActiveRepositoryAsync(Guid.NewGuid(), repo);
        Assert.Equal(Handling.Observe, watcher.ClassifyWorkTreePath(path));

        File.WriteAllText(rules, "note.txt\n");
        await messages.ChangeAsync();
        Assert.Equal(Handling.Refresh, watcher.ClassifyWorkTreePath(path));
        File.Delete(rules);
        await messages.ChangeAsync();
        Assert.Equal(Handling.Observe, watcher.ClassifyWorkTreePath(path));
        await watcher.SwitchActiveRepositoryAsync(null);
        Assert.Equal(Handling.Refresh, watcher.ClassifyWorkTreePath(path));
    }

    [Fact]
    public async Task ReplacingRootRulesWithAnIdenticalStampStillRefreshesTheMatcher()
    {
        using var root = TemporaryDirectory.Create("lovelygit-replace-rules-");
        var repo = WorkingTreeLocationTests.CreateRepository(root.Path, "checkout");
        var rules = Path.Combine(repo, ".gitignore");
        var original = Path.Combine(repo, "old.txt");
        var updated = Path.Combine(repo, "new.txt");
        File.WriteAllText(rules, "old.txt\n");
        var next = Path.Combine(root.Path, "next");
        File.WriteAllText(next, "new.txt\n");
        File.SetLastWriteTimeUtc(next, File.GetLastWriteTimeUtc(rules));
        var messages = new WorkingTreeLocationTests.Changes();
        using var watcher = new WorkingTreeWatcherService(messages, null!);
        await watcher.SwitchActiveRepositoryAsync(Guid.NewGuid(), repo);
        await WaitForHandlingAsync(watcher, original, Handling.Ignore);

        File.Move(next, rules, overwrite: true);
        await messages.ChangeAsync();
        await WaitForHandlingAsync(watcher, updated, Handling.Ignore);
        Assert.Equal(Handling.Observe, watcher.ClassifyWorkTreePath(original));
    }

    [Fact]
    public async Task CoreIgnorecaseChangesReconcileWithoutEditingTheCheckout()
    {
        using var root = TemporaryDirectory.Create("lovelygit-case-policy-");
        var repo = WorkingTreeLocationTests.CreateRepository(root.Path, "checkout");
        var config = Path.Combine(repo, ".git", "config");
        File.WriteAllText(config, "[core]\nignorecase = true\n");
        File.WriteAllText(Path.Combine(repo, ".gitignore"), "*.txt\n");
        var path = Path.Combine(repo, "note.TXT");
        File.WriteAllText(path, "unchanged");
        var messages = new WorkingTreeLocationTests.Changes();
        using var watcher = new WorkingTreeWatcherService(messages, null!);
        var id = Guid.NewGuid();
        await watcher.SwitchActiveRepositoryAsync(id, repo);
        await WaitForHandlingAsync(watcher, path, Handling.Ignore);

        File.WriteAllText(config + ".lock", "[core]\nignorecase = false\n");
        File.Move(config + ".lock", config, overwrite: true);
        await WaitForHandlingAsync(watcher, path, Handling.Observe);
        Assert.Equal(id, (await messages.ChangeAsync()).RepositoryId);
        Assert.Equal("unchanged", File.ReadAllText(path));
    }

    private static async Task WaitForHandlingAsync(WorkingTreeWatcherService watcher, string path, Handling expected)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (watcher.ClassifyWorkTreePath(path) != expected)
        {
            if (timeout.IsCancellationRequested) Assert.Equal(expected, watcher.ClassifyWorkTreePath(path));
            await Task.Delay(15);
        }
    }
}
