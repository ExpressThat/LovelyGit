using ExpressThat.LovelyGit.Services.Git.WorkingTree;

namespace LovelyGit.Tests.Git.WorkingTree;

public sealed partial class WorkingTreeLocationTests
{
    [Fact]
    public async Task RestoreDuringRecoveryWatchSetupFollowsAnIncompleteGitDirectory()
    {
        using var root = TemporaryDirectory.Create("lovelygit-watch-incomplete-");
        var selected = Directory.CreateDirectory(Path.Combine(root.Path, "selected")).FullName;
        var changes = new Changes();
        var id = Guid.NewGuid();
        var installs = 0;
        using var watcher = new WorkingTreeWatcherService(changes, null!)
        {
            CreateEntryWatcher = parent =>
            {
                if (parent == selected && ++installs == 1)
                    Directory.CreateDirectory(Path.Combine(selected, ".git", "objects"));
                return new FileSystemWatcher(parent);
            },
        };

        await watcher.SwitchActiveRepositoryAsync(id, selected);
        Assert.False(changes.HasPendingLocation);
        File.WriteAllText(Path.Combine(selected, ".git", "HEAD"), "ref: refs/heads/main\n");
        Assert.Equal(id, (await changes.LocationAsync()).RepositoryId);
        File.WriteAllText(Path.Combine(selected, "first.txt"), "saved");
        Assert.Contains((await changes.ChangeAsync()).ObservedChanges, entry => entry.Path == "first.txt");
        Assert.Equal(2, installs);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RestoreDuringRecoveryWatchSetupObservesTheFirstEdit(bool headOnly)
    {
        using var root = TemporaryDirectory.Create("lovelygit-watch-install-");
        var selected = Path.Combine(root.Path, "selected");
        var changes = new Changes();
        var id = Guid.NewGuid();
        var restored = false;
        using var watcher = new WorkingTreeWatcherService(changes, null!)
        {
            CreateEntryWatcher = parent =>
            {
                if (!restored && parent == selected)
                {
                    // Discovery failed and no metadata notifications are active yet.
                    restored = true;
                    CreateRepository(root.Path, "selected");
                }
                return new FileSystemWatcher(parent);
            },
        };
        await watcher.SwitchActiveRepositoryAsync(id, selected);
        var staging = Directory.CreateDirectory(Path.Combine(root.Path, "staging"));
        if (headOnly) staging.CreateSubdirectory(Path.Combine(".git", "objects"));
        Directory.Move(staging.FullName, selected);

        Assert.Equal(id, (await changes.LocationAsync()).RepositoryId);
        Assert.True(restored);
        File.WriteAllText(Path.Combine(selected, "first.txt"), "saved");
        var change = await changes.ChangeAsync();
        Assert.Equal(id, change.RepositoryId);
        Assert.Contains(change.ObservedChanges, entry => entry.Path == "first.txt");
        Assert.False(changes.HasPendingLocation);
        await watcher.SwitchActiveRepositoryAsync(null);
        Assert.Equal(0, watcher.WatcherCount);
    }
}
