using System.Diagnostics;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using Xunit.Abstractions;

namespace LovelyGit.Tests.Git.WorkingTree;

[Collection(PerformanceTestCollection.Name)]
public sealed class WorkingTreeWatcherStartupTests(ITestOutputHelper output)
{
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
