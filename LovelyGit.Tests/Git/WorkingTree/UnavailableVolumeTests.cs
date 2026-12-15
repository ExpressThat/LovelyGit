using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using Microsoft.Extensions.Time.Testing;
using static LovelyGit.Tests.Git.WorkingTree.WorkingTreeLocationTests;

namespace LovelyGit.Tests.Git.WorkingTree;

public sealed class UnavailableVolumeTests
{
    private readonly FakeTimeProvider _clock = new();
    private readonly Changes _changes = new();
    private readonly Guid _id = Guid.NewGuid();
    private int _checks;

    [Fact]
    public async Task NoParentWatchBacksOffUntilTheActualRepositoryIsReady()
    {
        using var root = TemporaryDirectory.Create("lovelygit-no-drive-");
        var checkout = Path.Combine(root.Path, "drive", "selected");
        var offline = true;
        using var watcher = Watcher(_ => offline);
        await watcher.SwitchActiveRepositoryAsync(_id, checkout);
        await watcher.UpdateAvailabilityAsync(_id, checkout, false);
        Assert.Equal(0, watcher.WatcherCount);

        foreach (var delay in new[] { 2, 4, 8, 16, 30, 30 })
        {
            var before = _checks;
            _clock.Advance(TimeSpan.FromSeconds(delay - 1));
            Assert.Equal(before, _checks);
            _clock.Advance(TimeSpan.FromSeconds(1));
            Assert.Equal(before + 1, _checks);
            Assert.False(_changes.HasPendingLocation);
            Assert.False(Directory.Exists(checkout));
        }

        // An empty folder at the right path must not enable repository commands.
        Directory.CreateDirectory(checkout);
        _clock.Advance(TimeSpan.FromSeconds(30));
        Assert.Equal(7, _checks);
        Assert.False(_changes.HasPendingLocation);
        Assert.Empty(Directory.EnumerateFileSystemEntries(checkout));

        offline = false;
        CreateRepository(Path.Combine(root.Path, "drive"), "selected");
        _clock.Advance(TimeSpan.FromSeconds(30));
        await VerifyRestoredAsync(checkout);
        Assert.Equal(8, _checks);
        Assert.True(watcher.WatcherCount >= 2);
    }

    [Fact]
    public async Task LocalMarkerWatchCannotObserveADisconnectedLinkedAdminDirectory()
    {
        using var root = TemporaryDirectory.Create("lovelygit-no-admin-drive-");
        var checkout = Directory.CreateDirectory(Path.Combine(root.Path, "work")).FullName;
        var storage = Directory.CreateDirectory(Path.Combine(root.Path, "storage")).FullName;
        var marker = Path.Combine(checkout, ".git");
        const string pointer = "gitdir: ../storage/primary/.git/worktrees/work\n";
        File.WriteAllText(marker, pointer);
        using var watcher = Watcher(path => path == storage);
        await watcher.SwitchActiveRepositoryAsync(_id, checkout);
        await watcher.UpdateAvailabilityAsync(_id, checkout, false);
        Assert.True(watcher.WatcherCount > 0);

        Assert.NotNull(await RepositoryRootCheck.GetErrorAsync(checkout));
        Assert.False(_changes.HasPendingLocation);
        var primary = CreateRepository(storage, "primary");
        var admin = Directory.CreateDirectory(Path.Combine(primary, ".git", "worktrees", "work"));
        File.WriteAllText(Path.Combine(admin.FullName, "commondir"), "../..\n");
        File.WriteAllText(Path.Combine(admin.FullName, "HEAD"), "ref: refs/heads/topic\n");

        _clock.Advance(TimeSpan.FromSeconds(2));
        await VerifyRestoredAsync(checkout);
        Assert.Equal(1, _checks);
        Assert.Equal(pointer, File.ReadAllText(marker));
    }

    [Fact]
    public async Task RestoredParentWatchStopsRetriesBeforeTheCheckoutReturns()
    {
        using var root = TemporaryDirectory.Create("lovelygit-watch-rearmed-");
        var checkout = Path.Combine(root.Path, "selected");
        var unavailable = true;
        using var watcher = Watcher(_ => unavailable);
        await watcher.SwitchActiveRepositoryAsync(_id, checkout);
        _clock.Advance(TimeSpan.FromSeconds(2));
        Assert.Equal(1, _checks);

        unavailable = false;
        await watcher.UpdateAvailabilityAsync(_id, checkout, false);
        Assert.Equal(1, watcher.WatcherCount);
        _clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(1, _checks);
        Assert.False(_changes.HasPendingLocation);
        CreateRepository(root.Path, "selected");
        await VerifyRestoredAsync(checkout);
        Assert.Equal(1, _checks);
    }

    [Fact]
    public async Task WatchableFoldersAndHealthyTabsNeverPoll()
    {
        using var root = TemporaryDirectory.Create("lovelygit-drive-native-");
        var checkout = Path.Combine(root.Path, "selected");
        using var watcher = Watcher(_ => false);
        await watcher.SwitchActiveRepositoryAsync(_id, checkout);
        await watcher.UpdateAvailabilityAsync(_id, checkout, false);
        _clock.Advance(TimeSpan.FromHours(1));
        Assert.Equal(0, _checks);
        CreateRepository(root.Path, "selected");
        await VerifyRestoredAsync(checkout);
        Assert.Equal(0, _checks);
    }

    [Fact]
    public async Task ManualRetryStopsThePendingCheckWithoutRefreshingTwice()
    {
        using var root = TemporaryDirectory.Create("lovelygit-no-watch-retry-");
        var checkout = Path.Combine(root.Path, "selected");
        using var watcher = Watcher(_ => true);
        await watcher.SwitchActiveRepositoryAsync(_id, checkout);
        _clock.Advance(TimeSpan.FromSeconds(2));
        Assert.Equal(1, _checks);
        CreateRepository(root.Path, "selected");
        await watcher.UpdateAvailabilityAsync(_id, checkout, true);
        _clock.Advance(TimeSpan.FromHours(1));
        File.WriteAllText(Path.Combine(checkout, "first.txt"), "edit");
        Assert.Contains((await _changes.ChangeAsync()).ObservedChanges, item => item.Path == "first.txt");
        Assert.Equal(1, _checks);
        Assert.False(_changes.HasPendingLocation);
    }

    [Theory]
    [InlineData("deselect")]
    [InlineData("switch")]
    [InlineData("dispose")]
    [InlineData("manual")]
    public async Task SlowReadCannotOverlapOrReviveItsOldTab(string action)
    {
        using var root = TemporaryDirectory.Create("lovelygit-delayed-volume-");
        var checkout = Path.Combine(root.Path, "selected");
        var next = CreateRepository(root.Path, "next");
        var pending = new TaskCompletionSource<string?>();
        using var watcher = Watcher(_ => true, _ => pending.Task);
        await watcher.SwitchActiveRepositoryAsync(_id, checkout);
        _clock.Advance(TimeSpan.FromSeconds(2));
        _clock.Advance(TimeSpan.FromHours(1));
        Assert.Equal(1, _checks);

        var nextId = Guid.NewGuid();
        switch (action)
        {
            case "deselect":
                await watcher.SwitchActiveRepositoryAsync(null);
                break;
            case "switch":
                await watcher.SwitchActiveRepositoryAsync(nextId, next);
                break;
            case "manual":
                CreateRepository(root.Path, "selected");
                await watcher.UpdateAvailabilityAsync(_id, checkout, true);
                break;
            case "dispose":
                watcher.Dispose();
                break;
        }
        pending.SetResult(null);
        _clock.Advance(TimeSpan.FromHours(1));
        await Task.Delay(160);
        Assert.Equal(1, _checks);
        Assert.False(_changes.HasPendingLocation);
        if (action is "dispose" or "deselect")
        {
            Assert.Equal(0, watcher.WatcherCount);
            return;
        }
        var active = action == "switch" ? next : checkout;
        File.WriteAllText(Path.Combine(active, "after.txt"), "still open");
        Assert.Equal(action == "switch" ? nextId : _id, (await _changes.ChangeAsync()).RepositoryId);
    }

    [Fact]
    public async Task AnAccessErrorDuringAProbeLeavesTheRetryAvailable()
    {
        using var root = TemporaryDirectory.Create("lovelygit-no-watch-denied-");
        var checkout = Path.Combine(root.Path, "selected");
        using var watcher = Watcher(_ => true, path => _checks == 1
            ? Task.FromException<string?>(new UnauthorizedAccessException("Drive is locked"))
            : RepositoryRootCheck.GetErrorAsync(path));
        await watcher.SwitchActiveRepositoryAsync(_id, checkout);
        _clock.Advance(TimeSpan.FromSeconds(2));
        Assert.Equal(1, _checks);
        Assert.False(_changes.HasPendingLocation);
        Assert.False(Directory.Exists(checkout));
        CreateRepository(root.Path, "selected");
        _clock.Advance(TimeSpan.FromSeconds(4));
        await VerifyRestoredAsync(checkout);
        Assert.Equal(2, _checks);
    }

    private WorkingTreeWatcherService Watcher(
        Func<string, bool> unavailable, Func<string, Task<string?>>? check = null) =>
        new(_changes, null!)
        {
            RecoveryClock = _clock,
            CreateEntryWatcher = path => unavailable(path)
                ? throw new IOException("Filesystem notifications unavailable.")
                : new FileSystemWatcher(path),
            CheckRecoveryAsync = path =>
            {
                _checks++;
                return check != null ? check(path) : RepositoryRootCheck.GetErrorAsync(path);
            },
        };

    private async Task VerifyRestoredAsync(string checkout)
    {
        Assert.Equal(_id, (await _changes.LocationAsync()).RepositoryId);
        Assert.Null(await RepositoryRootCheck.GetErrorAsync(checkout));
        _clock.Advance(TimeSpan.FromHours(1));
        File.WriteAllText(Path.Combine(checkout, "restored.txt"), "available");
        var change = await _changes.ChangeAsync();
        Assert.Equal(_id, change.RepositoryId);
        Assert.Contains(change.ObservedChanges, item => item.Path == "restored.txt");
        Assert.False(_changes.HasPendingLocation);
    }
}
