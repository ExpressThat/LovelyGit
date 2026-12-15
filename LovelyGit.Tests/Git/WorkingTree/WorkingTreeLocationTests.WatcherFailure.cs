using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using Microsoft.Extensions.Time.Testing;

namespace LovelyGit.Tests.Git.WorkingTree;

public sealed partial class WorkingTreeLocationTests
{
    [Fact]
    public async Task LosingTheLastParentWatchStartsRecoveryAndReattachesOnReturn()
    {
        using var root = TemporaryDirectory.Create("lovelygit-dropped-watch-");
        var checkout = Path.Combine(root.Path, "selected");
        var id = Guid.NewGuid();
        var changes = new Changes();
        var clock = new FakeTimeProvider();
        var disconnected = false;
        DisconnectableWatcher? parent = null;
        using var watcher = new WorkingTreeWatcherService(changes, null!)
        {
            RecoveryClock = clock,
            CreateEntryWatcher = path =>
            {
                if (disconnected) throw new NotSupportedException("Notifications unavailable");
                return parent = new DisconnectableWatcher(path);
            },
        };
        await watcher.SwitchActiveRepositoryAsync(id, checkout);
        Assert.Equal(1, watcher.WatcherCount);
        disconnected = true;
        var original = Assert.IsType<DisconnectableWatcher>(parent);
        original.Disconnect();
        Assert.Equal(id, (await changes.LocationAsync()).RepositoryId);
        Assert.Equal(0, watcher.WatcherCount);
        Assert.False(Directory.Exists(checkout));

        CreateRepository(root.Path, "selected");
        disconnected = false;
        clock.Advance(TimeSpan.FromSeconds(2));
        Assert.Equal(id, (await changes.LocationAsync()).RepositoryId);
        Assert.NotSame(original, parent);
        Assert.True(watcher.WatcherCount >= 2);

        Directory.Move(checkout, Path.Combine(root.Path, "moved"));
        Assert.Equal(id, (await changes.LocationAsync()).RepositoryId);
        Assert.False(Directory.Exists(checkout));
        Assert.Equal(1, watcher.WatcherCount);
        await watcher.SwitchActiveRepositoryAsync(null);
        Assert.Equal(0, watcher.WatcherCount);
    }

    private sealed class DisconnectableWatcher(string path) : FileSystemWatcher(path)
    {
        internal void Disconnect() => OnError(new ErrorEventArgs(new IOException("Drive disconnected")));
    }
}
