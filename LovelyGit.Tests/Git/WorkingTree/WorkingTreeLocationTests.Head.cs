using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;

namespace LovelyGit.Tests.Git.WorkingTree;

public sealed partial class WorkingTreeLocationTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BrokenHeadTriggersRecoveryAndResumesGraphEventsAfterRepair(bool linked)
    {
        using var root = TemporaryDirectory.Create("lovelygit-head-recovery-");
        var (checkout, common, admin) = linked ? Link(root.Path) : Primary(root.Path);
        var id = Guid.NewGuid();
        var changes = new Changes();
        using var watcher = new WorkingTreeWatcherService(changes, null!);
        var head = Path.Combine(admin, "HEAD");
        if (linked)
            File.WriteAllText(Path.Combine(common, "config"), "[extensions]\nobjectFormat = sha256\n");
        var valid = new string('a', linked ? 64 : 40);
        var broken = linked ? new string('b', 40) : "ref: refs/heads/.invalid";
        File.WriteAllText(head, valid);
        await watcher.SwitchActiveRepositoryAsync(id, checkout);
        Assert.Null(await RepositoryRootCheck.GetErrorAsync(checkout));

        File.WriteAllText(head + ".lock", broken);
        File.Move(head + ".lock", head, overwrite: true);
        Assert.Equal(id, (await changes.LocationAsync()).RepositoryId);
        Assert.False(changes.HasPendingGraph);
        Assert.Contains("invalid HEAD", await RepositoryRootCheck.GetErrorAsync(checkout));
        await watcher.UpdateAvailabilityAsync(id, checkout, false);
        Assert.Equal(broken, File.ReadAllText(head));

        File.WriteAllText(head, valid);
        Assert.Equal(id, (await changes.LocationAsync()).RepositoryId);
        Assert.Null(await RepositoryRootCheck.GetErrorAsync(checkout));
        await watcher.UpdateAvailabilityAsync(id, checkout, true);
        File.WriteAllText(head, "ref: refs/heads/fixed\n");
        Assert.Equal(id, (await changes.GraphAsync()).RepositoryId);
        Assert.False(changes.HasPendingLocation);
        if (linked) Assert.Equal("ref: refs/heads/main\n", File.ReadAllText(Path.Combine(common, "HEAD")));
    }

    [Fact]
    public async Task DetachedLinkedCheckoutDetectsAndRecoversFromAnIncompatibleCommonConfig()
    {
        using var root = TemporaryDirectory.Create("lovelygit-detached-config-");
        var (checkout, common, admin) = Link(root.Path);
        var id = Guid.NewGuid();
        var changes = new Changes();
        using var watcher = new WorkingTreeWatcherService(changes, null!);
        var head = Path.Combine(admin, "HEAD");
        var detached = new string('d', 40);
        File.WriteAllText(head, detached);
        var config = Path.Combine(common, "config");
        await watcher.SwitchActiveRepositoryAsync(id, checkout);
        Assert.Null(await RepositoryRootCheck.GetErrorAsync(checkout));

        File.WriteAllText(config, "[user]\nname = Test\n");
        await Task.Delay(340);
        Assert.False(changes.HasPendingLocation);
        Assert.False(changes.HasPendingGraph);
        Assert.False(changes.HasPendingChange);

        File.WriteAllText(config + ".lock", "[extensions]\nobjectFormat = sha256\n");
        File.Move(config + ".lock", config, overwrite: true);
        Assert.Equal(id, (await changes.LocationAsync()).RepositoryId);
        Assert.Contains("invalid HEAD", await RepositoryRootCheck.GetErrorAsync(checkout));
        await watcher.UpdateAvailabilityAsync(id, checkout, false);
        Assert.Equal(detached, File.ReadAllText(head));
        Assert.False(changes.HasPendingGraph);

        File.Delete(config);
        Assert.Equal(id, (await changes.LocationAsync()).RepositoryId);
        Assert.Null(await RepositoryRootCheck.GetErrorAsync(checkout));
        await watcher.UpdateAvailabilityAsync(id, checkout, true);
        File.WriteAllText(Path.Combine(common, "refs", "updated"), detached);
        Assert.Equal(id, (await changes.GraphAsync()).RepositoryId);
        Assert.Equal(detached, File.ReadAllText(head));
    }

    [Fact]
    public async Task EditingIdentityOnAnUnbornBranchDoesNotInvalidateTheCheckout()
    {
        using var root = TemporaryDirectory.Create("lovelygit-symbolic-config-");
        var (checkout, common, admin) = Primary(root.Path);
        var id = Guid.NewGuid();
        var changes = new Changes();
        using var watcher = new WorkingTreeWatcherService(changes, null!);
        await watcher.SwitchActiveRepositoryAsync(id, checkout);
        var config = Path.Combine(common, "config");
        File.WriteAllText(config + ".lock", "[user]\nname = New Identity\n");
        File.Move(config + ".lock", config);

        await Task.Delay(340);
        Assert.False(changes.HasPendingChange);
        Assert.False(changes.HasPendingGraph);
        Assert.False(changes.HasPendingLocation);
        Assert.Equal("ref: refs/heads/main\n", File.ReadAllText(Path.Combine(admin, "HEAD")));
        Assert.Null(await RepositoryRootCheck.GetErrorAsync(checkout));
        File.WriteAllText(Path.Combine(common, "refs", "main"), new string('a', 40));
        Assert.Equal(id, (await changes.GraphAsync()).RepositoryId);
    }

    private static (string Checkout, string Common, string Admin) Primary(string root)
    {
        var checkout = CreateRepository(root, "primary");
        var admin = Path.Combine(checkout, ".git");
        return (checkout, admin, admin);
    }
}
