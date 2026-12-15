using System.Diagnostics;
using Xunit.Abstractions;

namespace LovelyGit.Tests.Data;

[Collection(PerformanceTestCollection.Name)]
public sealed class CheckoutIdentityPerformanceTests(ITestOutputHelper output)
{
    [Fact]
    public async Task RepeatedCommandLookupsCheckOnlyTheSelectedCheckout()
    {
        using var fixture = new KnownRepositoryFixture();
        var root = fixture.RepositoryPath;
        var metadata = Directory.CreateDirectory(Path.Combine(root, ".git"));
        metadata.CreateSubdirectory("objects");
        File.WriteAllText(Path.Combine(metadata.FullName, "HEAD"), "ref: refs/heads/main\n");
        var store = fixture.Repositories;
        var saved = await store.RegisterAsync(root);
        await store.FindByIdAsync(saved.Id);
        const int count = 200;

        var timer = Stopwatch.GetTimestamp();
        var before = GC.GetTotalAllocatedBytes(true);
        for (var i = 0; i < count; i++) await store.FindSavedEntryAsync(saved.Id);
        var rawBytes = GC.GetTotalAllocatedBytes(true) - before;
        var rawTime = Stopwatch.GetElapsedTime(timer);

        timer = Stopwatch.GetTimestamp();
        before = GC.GetTotalAllocatedBytes(true);
        for (var i = 0; i < count; i++) await store.FindByIdAsync(saved.Id);
        var checkedBytes = GC.GetTotalAllocatedBytes(true) - before;
        var checkedTime = Stopwatch.GetElapsedTime(timer);

        output.WriteLine($"Lookup x{count} raw={rawTime.TotalMilliseconds:F2}ms/{rawBytes:N0}B " +
            $"guarded={checkedTime.TotalMilliseconds:F2}ms/{checkedBytes:N0}B");
        Assert.True(checkedBytes < 2_000_000, $"Command lookups allocated {checkedBytes:N0} bytes.");

        // A warm lookup must still notice a replacement before any watcher notification.
        Directory.Move(root, Path.Combine(fixture.RootPath, "moved"));
        Directory.CreateDirectory(Path.Combine(metadata.FullName, "objects"));
        File.WriteAllText(Path.Combine(metadata.FullName, "HEAD"), "ref: refs/heads/main\n");
        var error = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await store.FindByIdAsync(saved.Id));
        Assert.Contains("different checkout", error.Message);
        Assert.Equal(saved, Assert.Single(await store.GetAllAsync()));
    }
}
