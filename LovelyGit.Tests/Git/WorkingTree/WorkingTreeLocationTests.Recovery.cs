using System.Threading.Channels;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using Microsoft.Extensions.Time.Testing;

namespace LovelyGit.Tests.Git.WorkingTree;

public sealed partial class WorkingTreeLocationTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RepairingAnEmptyCommonPointerAfterStartupReopensTheTab(bool linked)
    {
        using var root = TemporaryDirectory.Create("lovelygit-restore-common-");
        var checkout = linked ? Link(root.Path).Checkout : CreateRepository(root.Path, "checkout");
        var paths = await GitRepositoryDiscovery.ResolveRepositoryPathsAsync(checkout, default);
        var pointer = Path.Combine(paths.WorktreeGitDirectory, "commondir");
        File.WriteAllText(pointer, "");
        var id = Guid.NewGuid();
        var changes = new Changes();
        using var watcher = new WorkingTreeWatcherService(changes, null!);
        await watcher.SwitchActiveRepositoryAsync(id, checkout);
        Assert.Contains("can’t read", await RepositoryRootCheck.GetErrorAsync(checkout));
        await watcher.UpdateAvailabilityAsync(id, checkout, false);

        if (linked) File.WriteAllText(pointer, "../..\n");
        else File.Delete(pointer);
        Assert.Equal(id, (await changes.LocationAsync()).RepositoryId);
        Assert.Null(await RepositoryRootCheck.GetErrorAsync(checkout));
        File.WriteAllText(Path.Combine(checkout, "resumed.txt"), "available");
        Assert.Contains((await changes.ChangeAsync()).ObservedChanges, item => item.Path == "resumed.txt");
    }

    [Theory]
    [InlineData("HEAD")]
    [InlineData("objects")]
    [InlineData("commondir")]
    public async Task RepairOutsideALinkedCheckoutResumesEvents(string name)
    {
        using var root = TemporaryDirectory.Create("lovelygit-linked-repair-");
        var (checkout, git, admin) = Link(root.Path);
        var backup = Path.Combine(root.Path, "saved");
        var path = Path.Combine(name == "objects" ? git : admin, name);
        var id = Guid.NewGuid();
        var changes = new Changes();
        using var watcher = new WorkingTreeWatcherService(changes, null!);
        await watcher.SwitchActiveRepositoryAsync(id, checkout);
        var baseline = watcher.WatcherCount;

        if (name == "objects") Directory.Move(path, backup);
        else if (name == "commondir") File.WriteAllText(path, "../unavailable\n");
        else File.Move(path, backup);
        Assert.Equal(id, (await changes.LocationAsync()).RepositoryId);
        Assert.NotNull(await RepositoryRootCheck.GetErrorAsync(checkout));
        await watcher.UpdateAvailabilityAsync(id, checkout, false);
        var offline = watcher.WatcherCount;
        await watcher.UpdateAvailabilityAsync(id, checkout, false);
        Assert.Equal(offline, watcher.WatcherCount);

        if (name == "objects") Directory.Move(backup, path);
        else if (name == "commondir") File.WriteAllText(path, "../..\n");
        else File.Move(backup, path);
        Assert.Equal(id, (await changes.LocationAsync()).RepositoryId);
        Assert.Null(await RepositoryRootCheck.GetErrorAsync(checkout));
        await watcher.UpdateAvailabilityAsync(id, checkout, true);
        Assert.Equal(baseline, watcher.WatcherCount);

        File.WriteAllText(Path.Combine(admin, "HEAD"), "ref: refs/heads/fixed\n");
        Assert.Equal(id, (await changes.GraphAsync()).RepositoryId);
        await watcher.SwitchActiveRepositoryAsync(null);
        Assert.Equal(0, watcher.WatcherCount);
    }

    [Fact]
    public async Task LinkedCheckoutFileWritesAreNotReportedAsLocalEdits()
    {
        using var root = TemporaryDirectory.Create("lovelygit-checkout-events-");
        var (checkout, _, admin) = Link(root.Path);
        var id = Guid.NewGuid();
        var changes = new Changes();
        using var watcher = new WorkingTreeWatcherService(changes, null!);
        var file = Path.Combine(checkout, "readme.txt");
        var index = Path.Combine(admin, "index");
        File.WriteAllText(file, "before");
        File.WriteAllText(index + ".lock", "updated index");
        await watcher.SwitchActiveRepositoryAsync(id, checkout);

        File.WriteAllText(file, "after");
        File.Move(index + ".lock", index);
        File.WriteAllText(Path.Combine(admin, "HEAD"), "ref: refs/heads/after\n");
        var status = await changes.ChangeAsync();
        Assert.Equal(id, status.RepositoryId);
        Assert.Empty(status.ObservedChanges);
        Assert.Equal(id, (await changes.GraphAsync()).RepositoryId);

        File.WriteAllText(file, "local");
        Assert.Contains((await changes.ChangeAsync()).ObservedChanges, change => change.Path == "readme.txt");
    }

    [Fact]
    public async Task NoCheckoutBisectAdvancesEvenWhenTheWorktreeHeadIsUnchanged()
    {
        using var root = TemporaryDirectory.Create("lovelygit-linked-bisect-");
        var (checkout, _, admin) = Link(root.Path);
        var changes = new Changes();
        var id = Guid.NewGuid();
        using var watcher = new WorkingTreeWatcherService(changes, null!);
        await watcher.SwitchActiveRepositoryAsync(id, checkout);

        File.WriteAllText(Path.Combine(admin, "BISECT_HEAD"), new string('a', 40) + "\n");
        Assert.Equal(id, (await changes.GraphAsync()).RepositoryId);
        File.WriteAllText(Path.Combine(admin, "BISECT_HEAD"), new string('b', 40) + "\n");
        Assert.Equal(id, (await changes.GraphAsync()).RepositoryId);
        Assert.Equal("ref: refs/heads/test\n", File.ReadAllText(Path.Combine(admin, "HEAD")));
        Assert.False(changes.HasPendingLocation);
    }

    [Fact]
    public async Task UnchangedHeadAndLockActivityDoNotRebuildGraphButPackedRefReplacementDoes()
    {
        using var root = TemporaryDirectory.Create("lovelygit-head-noop-");
        var checkout = CreateRepository(root.Path, "checkout");
        var git = Path.Combine(checkout, ".git");
        var id = Guid.NewGuid();
        var changes = new Changes();
        using var watcher = new WorkingTreeWatcherService(changes, null!);
        await watcher.SwitchActiveRepositoryAsync(id, checkout);

        var packed = Path.Combine(git, "packed-refs");
        var head = Path.Combine(git, "HEAD");
        File.WriteAllText(head, File.ReadAllText(head));
        File.WriteAllText(packed + ".lock", $"{new string('a', 40)} refs/heads/main\n");
        await Task.Delay(350);
        Assert.False(changes.HasPendingLocation);
        Assert.False(changes.HasPendingGraph);

        File.Move(packed + ".lock", packed);
        Assert.Equal(id, (await changes.GraphAsync()).RepositoryId);
        var timestamp = File.GetLastWriteTimeUtc(packed);
        File.WriteAllText(packed + ".lock", $"{new string('b', 40)} refs/heads/main\n");
        File.SetLastWriteTimeUtc(packed + ".lock", timestamp);
        File.Move(packed + ".lock", packed, overwrite: true);
        Assert.Equal(id, (await changes.GraphAsync()).RepositoryId);
    }

    [Fact]
    public async Task SwitchingTabsCancelsPendingRefBurstWithoutLeakingToNewOwner()
    {
        using var root = TemporaryDirectory.Create("lovelygit-burst-switch-");
        var first = CreateRepository(root.Path, "first");
        var second = CreateRepository(root.Path, "second");
        var firstId = Guid.NewGuid();
        var id = Guid.NewGuid();
        var changes = new Changes();
        // The real worktree timer may fire before Windows delivers the end of a burst.
        // Observe graph timer arms independently before advancing simulated time.
        var clock = new ObservedGraphClock();
        using var watcher = new WorkingTreeWatcherService(changes, null!, graphClock: clock);
        await watcher.SwitchActiveRepositoryAsync(firstId, first);
        await PublishRefAsync(first, "saved", 'a');
        Assert.Equal(firstId, (await changes.ChangeAsync()).RepositoryId);
        clock.Advance(TimeSpan.FromMilliseconds(199));
        Assert.False(changes.HasPendingGraph);
        await watcher.SwitchActiveRepositoryAsync(id, second);
        clock.Advance(TimeSpan.FromMilliseconds(300));
        Assert.False(changes.HasPendingGraph);
        for (var index = 0; index < 12; index++)
            await PublishRefAsync(second, $"tag-{index}", 'b');
        Assert.Equal(id, (await changes.ChangeAsync()).RepositoryId);
        clock.Advance(TimeSpan.FromMilliseconds(199));
        Assert.False(changes.HasPendingGraph);
        clock.Advance(TimeSpan.FromMilliseconds(1));
        Assert.Equal(id, (await changes.GraphAsync()).RepositoryId);
        clock.Advance(TimeSpan.FromMilliseconds(300));
        Assert.False(changes.HasPendingGraph);

        async Task PublishRefAsync(string checkout, string name, char hash)
        {
            // Publish by one atomic move. Creating and writing a file in place
            // can send several notifications, including one after the test advances.
            var source = Path.Combine(root.Path, name);
            File.WriteAllText(source, new string(hash, 40));
            File.Move(source, Path.Combine(checkout, ".git", "refs", name));
            await clock.WaitForArmAsync();
        }
    }

    private sealed class ObservedGraphClock : TimeProvider
    {
        private readonly FakeTimeProvider _clock = new();
        private readonly Channel<TimeSpan> _arms = Channel.CreateUnbounded<TimeSpan>();

        public override long TimestampFrequency => _clock.TimestampFrequency;
        public override long GetTimestamp() => _clock.GetTimestamp();
        public void Advance(TimeSpan interval) => _clock.Advance(interval);

        public async Task WaitForArmAsync()
        {
            var due = await _arms.Reader.ReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Equal(TimeSpan.FromMilliseconds(200), due);
        }

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) =>
            new ObservedTimer(_clock.CreateTimer(callback, state, dueTime, period), _arms.Writer);

        private sealed class ObservedTimer(ITimer timer, ChannelWriter<TimeSpan> arms) : ITimer
        {
            public bool Change(TimeSpan dueTime, TimeSpan period)
            {
                var changed = timer.Change(dueTime, period);
                if (changed && dueTime != Timeout.InfiniteTimeSpan) arms.TryWrite(dueTime);
                return changed;
            }

            public void Dispose() => timer.Dispose();
            public ValueTask DisposeAsync() => timer.DisposeAsync();
        }
    }
}
