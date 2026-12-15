using System.Diagnostics;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using Xunit.Abstractions;

namespace LovelyGit.Tests.Data;

[Collection(PerformanceTestCollection.Name)]
public sealed class CheckoutIdentityPerformanceTests(ITestOutputHelper output)
{
    [Fact]
    public async Task RemotePreflightStaysBoundedAndChecksLaterSteps()
    {
        using var fixture = new KnownRepositoryFixture();
        var root = fixture.RepositoryPath;
        var metadata = Directory.CreateDirectory(Path.Combine(root, ".git"));
        metadata.CreateSubdirectory("objects");
        var head = Path.Combine(metadata.FullName, "HEAD");
        File.WriteAllText(head, "ref: refs/heads/main\n");
        var store = fixture.Repositories;
        var saved = await store.RegisterAsync(root);
        const int count = 100;
        GitRepositoryPaths? selected = null;

        async Task PreviousAsync()
        {
            var tab = await store.FindByIdAsync(saved.Id);
            selected = await GitRepositoryDiscovery.ResolveRepositoryPathsAsync(tab.Path!, default);
        }

        Task ReservedAsync() => store.WithVerifiedCheckoutAsync(saved.Id, async resolve =>
        {
            selected = await resolve(default);
        });

        await PreviousAsync();
        await ReservedAsync();
        foreach (var sample in new (string Name, Func<Task> Check)[] { ("previous", PreviousAsync), ("reserved", ReservedAsync) })
        {
            selected = null;
            var start = Stopwatch.GetTimestamp();
            var before = GC.GetTotalAllocatedBytes(true);
            for (var i = 0; i < count; i++) await sample.Check();
            var bytes = GC.GetTotalAllocatedBytes(true) - before;
            var elapsed = Stopwatch.GetElapsedTime(start);
            output.WriteLine($"{sample.Name} x{count} {elapsed.TotalMilliseconds:F2}ms/{bytes:N0}B");
            Assert.Equal(root, selected?.WorkTreeDirectory);
            Assert.True(bytes < 2_000_000, $"Remote checks allocated {bytes:N0} bytes.");
        }

        await store.WithVerifiedCheckoutAsync(saved.Id, async resolve =>
        {
            Assert.Equal(root, (await resolve(default)).WorkTreeDirectory);
            File.WriteAllText(head, "invalid");
            var error = await Assert.ThrowsAsync<InvalidOperationException>(async () => await resolve(default));
            Assert.Contains("HEAD", error.Message);
        });
        Assert.Equal("invalid", File.ReadAllText(head));
    }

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
