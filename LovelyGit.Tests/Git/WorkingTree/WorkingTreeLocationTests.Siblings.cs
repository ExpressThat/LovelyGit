using ExpressThat.LovelyGit.Services.Git.WorkingTree;

namespace LovelyGit.Tests.Git.WorkingTree;

public sealed partial class WorkingTreeLocationTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RepairLockAndRemovalRefreshOnlyWorktreeRows(bool linked)
    {
        using var root = TemporaryDirectory.Create("lovelygit-sibling-events-");
        var (checkout, git, _) = Link(root.Path);
        var active = linked ? checkout : Path.GetDirectoryName(git)!;
        var admin = CreateAdmin(git, "portable");
        var portable = Path.Combine(root.Path, "Portable");
        var backlink = Path.Combine(admin, "gitdir");
        File.WriteAllText(backlink, "bad\0marker");
        var id = Guid.NewGuid();
        var changes = new Changes();
        using var watcher = new WorkingTreeWatcherService(changes, null!);
        await watcher.SwitchActiveRepositoryAsync(id, active);
        var handles = watcher.WatcherCount;
        File.WriteAllText(backlink, Path.Combine(portable, ".git"));
        var repaired = await changes.WorktreesAsync();
        Assert.Equal(id, repaired.RepositoryId);
        Assert.Equal(active, Assert.Single(repaired.Worktrees, row => row.IsCurrent).Path);
        Assert.False(Assert.Single(repaired.Worktrees, row => row.Path == portable).IsLocked);

        File.WriteAllText(Path.Combine(admin, "locked"), "Offline drive");
        var locked = await changes.WorktreesAsync();
        var item = Assert.Single(locked.Worktrees, row => row.Path == portable);
        Assert.True(item.IsLocked);
        Assert.Equal("Offline drive", item.LockReason);

        var head = Path.Combine(admin, "HEAD");
        File.WriteAllText(head + ".lock", "ref: refs/heads/review\n");
        File.Move(head + ".lock", head, overwrite: true);
        var switched = await changes.WorktreesAsync();
        Assert.Equal("review", Assert.Single(switched.Worktrees, row => row.Path == portable).BranchName);
        Assert.Equal(linked ? "test" : "main", Assert.Single(switched.Worktrees, row => row.IsCurrent).BranchName);

        Directory.Move(admin, Path.Combine(root.Path, "unregistered"));
        var removed = await changes.WorktreesAsync();
        Assert.DoesNotContain(removed.Worktrees, row => row.Path == portable);
        Assert.Equal(handles, watcher.WatcherCount);
        Assert.False(changes.HasPendingGraph);
        Assert.False(changes.HasPendingChange);
        Assert.False(changes.HasPendingLocation);
        await watcher.SwitchActiveRepositoryAsync(null);
        Assert.Equal(0, watcher.WatcherCount);
    }

    [Fact]
    public async Task ARefAndWorktreeChangeTogetherUseOneFullRefresh()
    {
        using var root = TemporaryDirectory.Create("lovelygit-mixed-refs-");
        var (checkout, git, _) = Link(root.Path);
        var admin = CreateAdmin(git, "portable");
        var changes = new Changes();
        var id = Guid.NewGuid();
        using var watcher = new WorkingTreeWatcherService(changes, null!);
        await watcher.SwitchActiveRepositoryAsync(id, checkout);
        File.WriteAllText(Path.Combine(admin, "locked"), "portable");
        File.WriteAllText(Path.Combine(git, "refs", "new"), new string('a', 40));

        Assert.Equal(id, (await changes.GraphAsync()).RepositoryId);
        Assert.Equal(id, (await changes.ChangeAsync()).RepositoryId);
        await Task.Delay(300);
        Assert.False(changes.HasPendingWorktrees);
        Assert.False(changes.HasPendingGraph);
        Assert.False(changes.HasPendingLocation);
    }

    [Fact]
    public async Task SiblingIndexLogsAndTransientFilesDoNotRefreshTheSelectedTab()
    {
        using var root = TemporaryDirectory.Create("lovelygit-sibling-noise-");
        var (checkout, git, _) = Link(root.Path);
        var admin = CreateAdmin(git, "other");
        var logs = Directory.CreateDirectory(Path.Combine(admin, "logs"));
        var changes = new Changes();
        using var watcher = new WorkingTreeWatcherService(changes, null!);
        await watcher.SwitchActiveRepositoryAsync(Guid.NewGuid(), checkout);
        File.WriteAllText(Path.Combine(admin, "index"), "updated");
        File.WriteAllText(Path.Combine(admin, "HEAD.lock"), "pending");
        File.WriteAllText(Path.Combine(logs.FullName, "HEAD"), "activity");
        await Task.Delay(380);
        Assert.False(changes.HasPendingWorktrees);
        Assert.False(changes.HasPendingChange);
        Assert.False(changes.HasPendingLocation);
        Assert.False(changes.HasPendingGraph);
    }

    [Fact]
    public async Task ChangingTabsCancelsAPendingWorktreeRefresh()
    {
        using var root = TemporaryDirectory.Create("lovelygit-sibling-cancel-");
        var (checkout, git, _) = Link(root.Path);
        var admin = CreateAdmin(git, "other");
        var second = CreateRepository(root.Path, "second");
        var changes = new Changes();
        using var watcher = new WorkingTreeWatcherService(changes, null!);
        await watcher.SwitchActiveRepositoryAsync(Guid.NewGuid(), checkout);
        File.WriteAllText(Path.Combine(admin, "locked"), "offline");
        await watcher.SwitchActiveRepositoryAsync(Guid.NewGuid(), second);
        await Task.Delay(360);
        Assert.False(changes.HasPendingWorktrees);
        Assert.False(changes.HasPendingChange);
        Assert.False(changes.HasPendingGraph);
    }
}
