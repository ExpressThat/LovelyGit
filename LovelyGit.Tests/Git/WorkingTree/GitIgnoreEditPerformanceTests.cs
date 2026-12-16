using System.Diagnostics;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using Xunit.Abstractions;

namespace LovelyGit.Tests.Git.WorkingTree;

[Collection(PerformanceTestCollection.Name)]
public sealed class GitIgnoreEditPerformanceTests(ITestOutputHelper output)
{
    [Fact]
    public async Task LargeRuleListDoesNotAllocateAStringForEachLine()
    {
        using var root = TemporaryDirectory.Create("lovelygit-ignore-edit-");
        InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(root.Path));
        var service = new GitIgnoreService();
        var file = Path.Combine(root.Path, ".gitignore");
        var resolve = TestCheckout.At(root.Path);
        async Task<GitIgnoreResult> Add() => (await service.AddExactPathAsync(
            resolve, "cache.bin", GitIgnoreTarget.Shared, default)).Result;
        await Add();
        var rules = string.Concat(Enumerable.Range(0, 100_000).Select(i => $"/build/{i:D6}.tmp\n"));
        await File.WriteAllTextAsync(file, rules);

        var before = GC.GetTotalAllocatedBytes(true);
        var start = Stopwatch.GetTimestamp();
        var added = await Add();
        var written = Stopwatch.GetElapsedTime(start);
        var second = Stopwatch.GetTimestamp();
        var duplicate = await Add();
        var skipped = Stopwatch.GetElapsedTime(second);
        var bytes = GC.GetTotalAllocatedBytes(true) - before;
        output.WriteLine($"WriteMs={written.TotalMilliseconds:F2}; DuplicateMs={skipped.TotalMilliseconds:F2}; Bytes={bytes:N0}");
        Assert.True(added.Added);
        Assert.False(duplicate.Added);
        Assert.Equal(rules + "/cache.bin", File.ReadAllText(file).TrimEnd());
        Assert.True(bytes < 2_000_000, $"Allocated {bytes:N0} bytes.");
    }
}
