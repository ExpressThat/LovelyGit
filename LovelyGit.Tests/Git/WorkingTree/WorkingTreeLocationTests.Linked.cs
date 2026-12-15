using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;

namespace LovelyGit.Tests.Git.WorkingTree;

public sealed partial class WorkingTreeLocationTests
{
    [Fact]
    public async Task LinkedCheckoutTracksItsOwnHeadAndTheSharedRefs()
    {
        using var root = TemporaryDirectory.Create("lovelygit-linked-events-");
        var (checkout, git, admin) = Link(root.Path);
        var id = Guid.NewGuid();
        var changes = new Changes();
        using var watcher = new WorkingTreeWatcherService(changes, null!);
        await watcher.SwitchActiveRepositoryAsync(id, checkout);

        var head = Path.Combine(admin, "HEAD");
        var before = File.GetLastWriteTimeUtc(head);
        File.WriteAllText(head + ".lock", "ref: refs/heads/next\n");
        File.Move(head + ".lock", head, overwrite: true);
        File.SetLastWriteTimeUtc(head, before);
        var switched = await changes.GraphAsync();
        Assert.Equal(id, switched.RepositoryId);
        Assert.Empty((await changes.ChangeAsync()).ObservedChanges);

        var tag = Path.Combine(git, "refs", "tags", "release");
        Directory.CreateDirectory(Path.GetDirectoryName(tag)!);
        File.WriteAllText(tag, new string('3', 40) + "\n");
        var tagged = await changes.GraphAsync();
        Assert.Equal(id, tagged.RepositoryId);
        Assert.True(tagged.Generation > switched.Generation);
        File.Move(tag, Path.Combine(root.Path, "old-tag"));
        Assert.Equal(id, (await changes.GraphAsync()).RepositoryId);
        Assert.False(changes.HasPendingLocation);
    }

    [Fact]
    public async Task RewritingLinkedPointerInPlaceDetachesOldWatchesAndCanRecoverFromInvalidContents()
    {
        using var root = TemporaryDirectory.Create("lovelygit-repoint-");
        var (checkout, git, admin) = Link(root.Path);
        var pointer = Path.Combine(checkout, ".git");
        var id = Guid.NewGuid();
        var changes = new Changes();
        using var watcher = new WorkingTreeWatcherService(changes, null!);
        await watcher.SwitchActiveRepositoryAsync(id, checkout);

        File.WriteAllText(pointer, "incomplete\n");
        Assert.Equal(id, (await changes.LocationAsync()).RepositoryId);
        Assert.NotNull(await RepositoryRootCheck.GetErrorAsync(checkout));
        await watcher.UpdateAvailabilityAsync(id, checkout, false);
        File.WriteAllText(Path.Combine(admin, "HEAD"), "ref: refs/heads/old\n");
        var newAdmin = CreateAdmin(git, "replacement");
        File.WriteAllText(pointer, $"gitdir: {Path.GetRelativePath(checkout, newAdmin)}\n");
        Assert.Equal(id, (await changes.LocationAsync()).RepositoryId);
        Assert.Null(await RepositoryRootCheck.GetErrorAsync(checkout));
        await watcher.UpdateAvailabilityAsync(id, checkout, true);
        File.WriteAllText(Path.Combine(newAdmin, "HEAD"), "ref: refs/heads/fixed\n");
        Assert.Equal(id, (await changes.GraphAsync()).RepositoryId);

        File.WriteAllText(Path.Combine(admin, "HEAD"), "ref: refs/heads/stale\n");
        await Task.Delay(360);
        Assert.False(changes.HasPendingGraph);
        Assert.Equal("ref: refs/heads/fixed\n", File.ReadAllText(Path.Combine(newAdmin, "HEAD")));
        await watcher.SwitchActiveRepositoryAsync(null);
        Assert.Equal(0, watcher.WatcherCount);
    }

    [Fact]
    public async Task LinkedIndexTriggersStatusButPrimaryIndexAndLockFilesAreNotUserChanges()
    {
        using var root = TemporaryDirectory.Create("lovelygit-index-events-");
        var (checkout, git, admin) = Link(root.Path);
        var id = Guid.NewGuid();
        var changes = new Changes();
        using var watcher = new WorkingTreeWatcherService(changes, null!);
        await watcher.SwitchActiveRepositoryAsync(id, checkout);

        File.WriteAllText(Path.Combine(git, "index"), "unrelated");
        File.WriteAllText(Path.Combine(admin, "index.lock"), "pending");
        File.WriteAllText(Path.Combine(git, "refs", "tag.lock"), "pending");
        await Task.Delay(340);
        Assert.False(changes.HasPendingChange);
        Assert.False(changes.HasPendingGraph);

        File.Move(Path.Combine(admin, "index.lock"), Path.Combine(admin, "index"));
        var status = await changes.ChangeAsync();
        Assert.Equal(id, status.RepositoryId);
        Assert.Empty(status.ObservedChanges);
        Assert.False(changes.HasPendingLocation);
    }

    [Theory]
    [InlineData("HEAD")]
    [InlineData("objects")]
    public async Task RestoringMissingMetadataInsideExistingDotGitRecoversTheTab(string name)
    {
        using var root = TemporaryDirectory.Create("lovelygit-partial-git-");
        var checkout = CreateRepository(root.Path, "selected");
        var path = Path.Combine(checkout, ".git", name);
        var backup = Path.Combine(root.Path, "saved");
        var id = Guid.NewGuid();
        var changes = new Changes();
        using var watcher = new WorkingTreeWatcherService(changes, null!);
        await watcher.SwitchActiveRepositoryAsync(id, checkout);

        if (name == "HEAD") File.Move(path, backup);
        else Directory.Move(path, backup);
        Assert.Equal(id, (await changes.LocationAsync()).RepositoryId);
        Assert.NotNull(await RepositoryRootCheck.GetErrorAsync(checkout));
        await watcher.UpdateAvailabilityAsync(id, checkout, false);
        if (name == "HEAD") File.Move(backup, path);
        else Directory.Move(backup, path);
        Assert.Equal(id, (await changes.LocationAsync()).RepositoryId);
        Assert.Null(await RepositoryRootCheck.GetErrorAsync(checkout));
        File.WriteAllText(Path.Combine(checkout, "back.txt"), "here");
        Assert.Contains((await changes.ChangeAsync()).ObservedChanges, change => change.Path == "back.txt");
        if (OperatingSystem.IsWindows()) Assert.Equal(2, watcher.WatcherCount);
    }

    private static (string Checkout, string Git, string Admin) Link(string root)
    {
        var primary = CreateRepository(root, "primary");
        var git = Path.Combine(primary, ".git");
        var admin = CreateAdmin(git, "linked");
        var checkout = Directory.CreateDirectory(Path.Combine(root, "linked")).FullName;
        File.WriteAllText(Path.Combine(checkout, ".git"), $"gitdir: {Path.GetRelativePath(checkout, admin)}\n");
        return (checkout, git, admin);
    }

    private static string CreateAdmin(string git, string name)
    {
        var admin = Directory.CreateDirectory(Path.Combine(git, "worktrees", name)).FullName;
        File.WriteAllText(Path.Combine(admin, "commondir"), "../..\n");
        File.WriteAllText(Path.Combine(admin, "HEAD"), "ref: refs/heads/test\n");
        return admin;
    }
}
