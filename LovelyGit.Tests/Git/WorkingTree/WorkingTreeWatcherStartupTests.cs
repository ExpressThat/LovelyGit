using System.Diagnostics;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using Xunit.Abstractions;

namespace LovelyGit.Tests.Git.WorkingTree;

[Collection(PerformanceTestCollection.Name)]
public sealed class WorkingTreeWatcherStartupTests(ITestOutputHelper output)
{
    [Fact]
    [Trait("Category", "Performance")]
    public async Task FileBurstSharesParentLookupsUntilTheNextNotification()
    {
        using var root = TemporaryDirectory.Create("lovelygit-watcher-burst-");
        var checkout = WorkingTreeLocationTests.CreateRepository(root.Path, "selected");
        var directory = Directory.CreateDirectory(Path.Combine(checkout, "src", "app", "main"));
        var path = Path.Combine(directory.FullName, "note.txt");
        var messages = new WorkingTreeLocationTests.Changes();
        using var watcher = new WorkingTreeWatcherService(messages, null!);
        await watcher.SwitchActiveRepositoryAsync(Guid.NewGuid(), checkout);
        Assert.Equal(WorkingTreeWatcherService.PathHandling.Observe, watcher.ClassifyWorkTreePath(path));

        var before = GC.GetAllocatedBytesForCurrentThread();
        var started = Stopwatch.GetTimestamp();
        var observed = 0;
        for (var i = 0; i < 5_000; i++)
        {
            if (watcher.ClassifyWorkTreePath(path) == WorkingTreeWatcherService.PathHandling.Observe) observed++;
        }
        var elapsed = Stopwatch.GetElapsedTime(started);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        output.WriteLine($"BurstMs={elapsed.TotalMilliseconds:F2}, AllocatedBytes={allocated:N0}");
        Assert.Equal(5_000, observed);
        Assert.True(allocated < 1_200_000, $"Watcher path burst allocated {allocated:N0} bytes");
    }

    [Fact]
    public async Task ReopeningARepositoryDoesNotScanUnrelatedRefs()
    {
        using var root = TemporaryDirectory.Create("lovelygit-watcher-cost-");
        var checkout = WorkingTreeLocationTests.CreateRepository(root.Path, "selected");
        var id = Guid.NewGuid();
        var changes = new WorkingTreeLocationTests.Changes();
        using var watcher = new WorkingTreeWatcherService(changes, null!);
        await watcher.SwitchActiveRepositoryAsync(id, checkout);
        await watcher.SwitchActiveRepositoryAsync(null);

        var commit = new string('a', 40);
        PackedRefFixture.AddBranches(checkout, commit, 100_000);
        // Deliberately exercise the former loose-ref enumeration cost as well.
        var tags = Directory.CreateDirectory(Path.Combine(checkout, ".git", "refs", "tags"));
        for (var index = 0; index < 512; index++)
            File.WriteAllText(Path.Combine(tags.FullName, $"tag-{index}"), commit + "\n");

        var before = GC.GetTotalAllocatedBytes(true);
        var started = Stopwatch.GetTimestamp();
        for (var index = 0; index < 3; index++)
        {
            await watcher.SwitchActiveRepositoryAsync(id, checkout);
            await watcher.SwitchActiveRepositoryAsync(null);
        }
        var elapsed = Stopwatch.GetElapsedTime(started);
        var allocated = GC.GetTotalAllocatedBytes(true) - before;
        output.WriteLine($"WatcherSwitchMs={elapsed.TotalMilliseconds:F2}, AllocatedBytes={allocated:N0}");
        Assert.Equal(0, watcher.WatcherCount);
        Assert.False(changes.HasPendingGraph);
        Assert.True(allocated < 450_000, $"Three watcher activations allocated {allocated:N0} bytes.");
    }
}
