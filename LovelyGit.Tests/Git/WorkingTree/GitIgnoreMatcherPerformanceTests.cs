using System.Diagnostics;
using System.Text;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using Xunit.Abstractions;

namespace LovelyGit.Tests.Git.WorkingTree;

[Collection(PerformanceTestCollection.Name)]
public sealed class GitIgnoreMatcherPerformanceTests(ITestOutputHelper output)
{
    [Fact]
    public async Task LoadAsync_HandlesManySimpleSuffixGlobsWithoutRegexOverhead()
    {
        using var root = TemporaryDirectory.Create("lovelygit-ignore-suffix-performance-");
        var gitDirectory = Directory.CreateDirectory(Path.Combine(root.Path, ".git"));
        Directory.CreateDirectory(Path.Combine(gitDirectory.FullName, "info"));
        await File.WriteAllTextAsync(Path.Combine(gitDirectory.FullName, "config"), "[core]\n");
        var ignore = new StringBuilder(150_000);
        for (var index = 0; index < 5_000; index++)
            ignore.Append("*.generated-").AppendLine(index.ToString("D5"));
        await File.WriteAllTextAsync(Path.Combine(root.Path, ".gitignore"), ignore.ToString());
        GC.Collect();
        var allocatedBefore = GC.GetTotalAllocatedBytes(precise: true);
        var startedAt = Stopwatch.GetTimestamp();

        var matcher = await GitIgnoreMatcher.LoadAsync(
            root.Path, gitDirectory.FullName, CancellationToken.None);

        var loadElapsed = Stopwatch.GetElapsedTime(startedAt);
        var allocated = GC.GetTotalAllocatedBytes(true) - allocatedBefore;
        startedAt = Stopwatch.GetTimestamp();
        Assert.True(matcher.IsIgnored("nested/file.generated-04999", isDirectory: false));
        Assert.False(matcher.IsIgnored("nested/file.generated-missing", isDirectory: false));
        var lookupElapsed = Stopwatch.GetElapsedTime(startedAt);
        output.WriteLine(
            $"LoadMs={loadElapsed.TotalMilliseconds:F2}; LookupMs={lookupElapsed.TotalMilliseconds:F2}; " +
            $"AllocatedBytes={allocated:N0}");
        Assert.True(loadElapsed < TimeSpan.FromMilliseconds(100), $"Glob load took {loadElapsed}.");
        Assert.True(lookupElapsed < TimeSpan.FromMilliseconds(100), $"Glob lookup took {lookupElapsed}.");
        Assert.True(allocated < 5_000_000, $"Glob load allocated {allocated:N0} bytes.");
    }

    [Fact]
    public async Task LoadAsync_StreamsLargeConfigAndIgnoreSources()
    {
        using var root = TemporaryDirectory.Create("lovelygit-ignore-performance-");
        var gitDirectory = Directory.CreateDirectory(Path.Combine(root.Path, ".git"));
        Directory.CreateDirectory(Path.Combine(gitDirectory.FullName, "info"));
        await File.WriteAllTextAsync(
            Path.Combine(gitDirectory.FullName, "config"), BuildConfig());
        await File.WriteAllTextAsync(
            Path.Combine(root.Path, ".gitignore"), BuildIgnoreFile());
        GC.Collect();
        var allocatedBefore = GC.GetTotalAllocatedBytes(precise: true);
        var startedAt = Stopwatch.GetTimestamp();

        var matcher = await GitIgnoreMatcher.LoadAsync(
            root.Path, gitDirectory.FullName, CancellationToken.None);

        var elapsed = Stopwatch.GetElapsedTime(startedAt);
        var allocated = GC.GetTotalAllocatedBytes(true) - allocatedBefore;
        startedAt = Stopwatch.GetTimestamp();
        Assert.True(matcher.IsIgnored("generated/file-09999.tmp", isDirectory: false));
        Assert.False(matcher.IsIgnored("source/file.cs", isDirectory: false));
        var lookupElapsed = Stopwatch.GetElapsedTime(startedAt);
        output.WriteLine(
            $"LoadMs={elapsed.TotalMilliseconds:F2}; LookupMs={lookupElapsed.TotalMilliseconds:F2}; " +
            $"AllocatedBytes={allocated:N0}");
        Assert.True(elapsed < TimeSpan.FromMilliseconds(100), $"Ignore load took {elapsed}.");
        Assert.True(lookupElapsed < TimeSpan.FromMilliseconds(100), $"Ignore lookup took {lookupElapsed}.");
        Assert.True(allocated < 5_000_000, $"Ignore load allocated {allocated:N0} bytes.");
    }

    [Fact]
    public async Task RepeatedNestedLookupsDoNotAllocateParentPaths()
    {
        using var root = TemporaryDirectory.Create("lovelygit-ignore-paths-");
        var git = Directory.CreateDirectory(Path.Combine(root.Path, ".git"));
        File.WriteAllText(Path.Combine(git.FullName, "config"), "[core]\n");
        File.WriteAllText(Path.Combine(root.Path, ".gitignore"), "build/\n*.tmp\n!keep.tmp\n");
        var matcher = await GitIgnoreMatcher.LoadAsync(root.Path, git.FullName, CancellationToken.None);
        const string path = "src/widgets/deep/nested/keep.tmp";
        Assert.False(matcher.IsIgnored(path, false));
        var before = GC.GetAllocatedBytesForCurrentThread();
        var ignored = 0;
        for (var i = 0; i < 10_000; i++)
        {
            if (matcher.IsIgnored(path, false)) ignored++;
        }
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        output.WriteLine($"Nested lookup allocations: {allocated:N0} bytes");
        Assert.Equal(0, ignored);
        Assert.True(allocated < 1024, $"Nested lookups allocated {allocated:N0} bytes");
    }

    private static string BuildConfig()
    {
        var config = new StringBuilder(1_000_000).AppendLine("[core]")
            .AppendLine("\tbare = false");
        for (var index = 0; index < 10_000; index++)
        {
            config.Append("[branch \"perf-").Append(index.ToString("D5"))
                .AppendLine("\"]").AppendLine("\tremote = origin")
                .Append("\tmerge = refs/heads/perf-").AppendLine(index.ToString("D5"));
        }
        return config.ToString();
    }

    private static string BuildIgnoreFile()
    {
        var ignore = new StringBuilder(4_000_000);
        for (var index = 0; index < 100_000; index++)
            ignore.Append("# explanatory comment ").AppendLine(index.ToString("D6"));
        for (var index = 0; index < 10_000; index++)
            ignore.Append("generated/file-").Append(index.ToString("D5")).AppendLine(".tmp");
        return ignore.ToString();
    }
}
