using System.Diagnostics;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Worktrees;
using LovelyGit.Tests.Git.WorkingTree;
using Xunit.Abstractions;

namespace LovelyGit.Tests.Git.Worktrees;

[Collection(PerformanceTestCollection.Name)]
public sealed class WorktreeLookupPerformanceTests(ITestOutputHelper output)
{
    [Fact]
    public async Task SelectingOneOfTwoHundredLinkedCheckoutsAvoidsHydratingEveryRow()
    {
        using var root = TemporaryDirectory.Create("lovelygit-worktree-lookup-");
        var main = Directory.CreateDirectory(Path.Combine(root.Path, "primary"));
        InitializedRepositoryTemplate.CopyInto(main);
        var paths = await TestCheckout.At(main.FullName)(default);
        for (var i = 0; i < 200; i++)
        {
            var admin = Directory.CreateDirectory(Path.Combine(paths.GitDirectory, "worktrees", $"linked-{i}"));
            var marker = Path.Combine(root.Path, $"checkout-{i}", ".git");
            File.WriteAllText(Path.Combine(admin.FullName, "gitdir"), marker);
            File.WriteAllText(Path.Combine(admin.FullName, "HEAD"), $"ref: refs/heads/feature/{i}");
            if (i % 3 == 0) File.WriteAllText(Path.Combine(admin.FullName, "locked"), $"Offline {i}");
        }

        var selected = Path.Combine(root.Path, "checkout-87");
        async Task<GitWorktree?> FromListAsync() =>
            (await GitWorktreeReader.ReadAsync(paths, default)).Single(row => row.Path == selected);
        Task<GitWorktree?> LookupAsync() => GitWorktreeReader.FindAsync(paths, selected, default);
        var expected = await FromListAsync();
        Assert.Equal("Offline 87", expected?.LockReason);
        Assert.Equal(expected, await LookupAsync());
        const int repeats = 4;
        var full = await MeasureAsync(FromListAsync);
        var lookup = await MeasureAsync(LookupAsync);
        output.WriteLine($"Full list: {full.Elapsed.TotalMilliseconds:N1} ms and {full.Bytes:N0} bytes");
        output.WriteLine($"Single checkout: {lookup.Elapsed.TotalMilliseconds:N1} ms and {lookup.Bytes:N0} bytes");
        Assert.True(lookup.Bytes < full.Bytes, $"Lookup allocated {lookup.Bytes} vs {full.Bytes} bytes.");

        async Task<(TimeSpan Elapsed, long Bytes)> MeasureAsync(Func<Task<GitWorktree?>> read)
        {
            GC.Collect();
            var allocated = GC.GetTotalAllocatedBytes(true);
            var start = Stopwatch.GetTimestamp();
            GitWorktree? last = null;
            for (var i = 0; i < repeats; i++) last = await read();
            var elapsed = Stopwatch.GetElapsedTime(start);
            var bytes = GC.GetTotalAllocatedBytes(true) - allocated;
            Assert.Equal(expected, last);
            return (elapsed, bytes);
        }
    }
}
