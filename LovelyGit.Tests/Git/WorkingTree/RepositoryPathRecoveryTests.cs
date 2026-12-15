using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using static LovelyGit.Tests.Git.WorkingTree.WorkingTreeLocationTests;

namespace LovelyGit.Tests.Git.WorkingTree;

public sealed class RepositoryPathRecoveryTests
{
    [Fact]
    public async Task RestoringOneAncestorAtATimeRearmsTheWatchUntilCheckoutReturns()
    {
        using var root = TemporaryDirectory.Create("lovelygit-parent-chain-");
        var projects = Path.Combine(root.Path, "projects");
        var team = Path.Combine(projects, "team");
        var checkout = Path.Combine(team, "app");
        var saved = CreateRepository(root.Path, "saved");
        var changes = new Changes();
        var id = Guid.NewGuid();
        using var watcher = new WorkingTreeWatcherService(changes, null!);
        await watcher.SwitchActiveRepositoryAsync(id, checkout);
        await watcher.UpdateAvailabilityAsync(id, checkout, false);

        Assert.Equal(1, watcher.WatcherCount);
        Directory.CreateDirectory(Path.Combine(root.Path, "projects-old", "team", "app"));
        await Task.Delay(260);
        Assert.False(changes.HasPendingLocation);
        Assert.False(Directory.Exists(projects));

        foreach (var folder in new[] { projects, team })
        {
            Directory.CreateDirectory(folder);
            Assert.Equal(id, (await changes.LocationAsync()).RepositoryId);
            Assert.NotNull(await RepositoryRootCheck.GetErrorAsync(checkout));
            await watcher.UpdateAvailabilityAsync(id, checkout, false);
            Assert.Equal(1, watcher.WatcherCount);
        }

        Directory.Move(saved, checkout);
        Assert.Equal(id, (await changes.LocationAsync()).RepositoryId);
        Assert.Null(await RepositoryRootCheck.GetErrorAsync(checkout));
        File.WriteAllText(Path.Combine(checkout, "restored.txt"), "back");
        var change = await changes.ChangeAsync();
        Assert.Equal(id, change.RepositoryId);
        Assert.Contains(change.ObservedChanges, file => file.Path == "restored.txt");

        Directory.Move(checkout, saved);
        Assert.Equal(id, (await changes.LocationAsync()).RepositoryId);
        Assert.False(Directory.Exists(checkout));
        await watcher.SwitchActiveRepositoryAsync(null);
        Assert.Equal(0, watcher.WatcherCount);
    }

    [Fact]
    public async Task WholeProjectRenameBackOpensOnlyTheSelectedCheckout()
    {
        using var root = TemporaryDirectory.Create("lovelygit-project-return-");
        var saved = Path.Combine(root.Path, "offline");
        var project = Path.Combine(root.Path, "projects");
        var checkout = Path.Combine(project, "team", "active");
        CreateRepository(Path.Combine(saved, "team"), "active");
        var changes = new Changes();
        var id = Guid.NewGuid();
        using var watcher = new WorkingTreeWatcherService(changes, null!);
        await watcher.SwitchActiveRepositoryAsync(Guid.NewGuid(), Path.Combine(root.Path, "old", "app"));
        CreateRepository(Path.Combine(root.Path, "old"), "app");
        await watcher.SwitchActiveRepositoryAsync(id, checkout);

        Directory.Move(saved, project);

        Assert.Equal(id, (await changes.LocationAsync()).RepositoryId);
        Assert.Null(await RepositoryRootCheck.GetErrorAsync(checkout));
        File.WriteAllText(Path.Combine(checkout, ".git", "HEAD"), "ref: refs/heads/restored\n");
        Assert.Equal(id, (await changes.GraphAsync()).RepositoryId);
        Directory.Move(checkout, saved);
        Assert.Equal(id, (await changes.LocationAsync()).RepositoryId);
        Assert.False(Directory.Exists(checkout));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RestoringAnExternalMetadataTreeReopensTheSelectedWorktree(bool separateCommon)
    {
        using var root = TemporaryDirectory.Create("lovelygit-admin-return-");
        var checkout = Directory.CreateDirectory(Path.Combine(root.Path, "work")).FullName;
        var saved = Path.Combine(root.Path, "backup");
        var primary = CreateRepository(saved, "main");
        var shared = Path.Combine(primary, ".git");
        var target = Path.Combine(root.Path, "storage");
        var common = Path.Combine(target, "main", ".git");
        var marker = Path.Combine(checkout, ".git");
        if (separateCommon)
        {
            Directory.CreateDirectory(marker);
            File.WriteAllText(Path.Combine(marker, "commondir"), Path.GetRelativePath(marker, common));
            File.WriteAllText(Path.Combine(marker, "HEAD"), "ref: refs/heads/working\n");
        }
        else
        {
            var admin = Directory.CreateDirectory(Path.Combine(shared, "worktrees", "work")).FullName;
            File.WriteAllText(Path.Combine(admin, "commondir"), "../..\n");
            File.WriteAllText(Path.Combine(admin, "HEAD"), "ref: refs/heads/working\n");
            File.WriteAllText(marker, "gitdir: ../storage/main/.git/worktrees/work\n");
        }

        var changes = new Changes();
        var id = Guid.NewGuid();
        using var watcher = new WorkingTreeWatcherService(changes, null!);
        await watcher.SwitchActiveRepositoryAsync(id, checkout);
        Assert.NotNull(await RepositoryRootCheck.GetErrorAsync(checkout));
        await watcher.UpdateAvailabilityAsync(id, checkout, false);
        Assert.False(Directory.Exists(target));

        Directory.Move(saved, target);

        Assert.Equal(id, (await changes.LocationAsync()).RepositoryId);
        Assert.Null(await RepositoryRootCheck.GetErrorAsync(checkout));
        await watcher.UpdateAvailabilityAsync(id, checkout, true);
        File.WriteAllText(Path.Combine(common, "refs", "new"), new string('a', 40));
        Assert.Equal(id, (await changes.GraphAsync()).RepositoryId);
        await watcher.SwitchActiveRepositoryAsync(null);
        Assert.Equal(0, watcher.WatcherCount);
    }
}
