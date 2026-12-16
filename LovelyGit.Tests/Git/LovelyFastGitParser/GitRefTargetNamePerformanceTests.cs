using System.Diagnostics;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Refs;
using LovelyGit.Tests.Git.WorkingTree;
using Xunit.Abstractions;

namespace LovelyGit.Tests.Git.LovelyFastGitParser;

[Collection(PerformanceTestCollection.Name)]
public sealed class GitRefTargetNamePerformanceTests(ITestOutputHelper output)
{
    [Fact]
    public async Task IncomingBranchLookupDoesNotMaterializeUnrelatedPackedRecords()
    {
        using var root = TemporaryDirectory.Create("lovelygit-incoming-label-");
        var packed = Path.Combine(root.Path, "packed-refs");
        var target = GitObjectId.Parse(new string('a', 40));
        var unrelated = new string('b', 40);
        using (var writer = File.CreateText(packed))
        {
            writer.WriteLine("# pack-refs with: peeled fully-peeled sorted");
            for (var i = 0; i < 20_000; i++)
                writer.WriteLine($"{unrelated} refs/heads/feature-{i:D5}");
            writer.Write($"{target} refs/heads/incoming/日本語");
        }

        Task<string?> Lookup() => GitRefTargetNameReader.FindBranchNameAsync(
            root.Path, GitObjectFormat.Sha1, target, default);
        Assert.Equal("incoming/日本語", await Lookup());
        var before = GC.GetTotalAllocatedBytes(true);
        var start = Stopwatch.GetTimestamp();
        var name = await Lookup();
        var elapsed = Stopwatch.GetElapsedTime(start);
        var bytes = GC.GetTotalAllocatedBytes(true) - before;
        output.WriteLine($"IncomingPackedMs={elapsed.TotalMilliseconds:F2}; AllocatedBytes={bytes:N0}");
        Assert.Equal("incoming/日本語", name);
        Assert.True(bytes < 500_000, $"Packed lookup allocated {bytes:N0} bytes.");
    }
}
