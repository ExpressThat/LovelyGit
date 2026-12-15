using System.Diagnostics;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Refs;
using LovelyGit.Tests.Git.WorkingTree;
using Xunit.Abstractions;

namespace LovelyGit.Tests.Git.LovelyFastGitParser;

[Collection(PerformanceTestCollection.Name)]
public sealed class NativeHeadLookupPerformanceTests(ITestOutputHelper output)
{
    [Fact]
    public async Task SingleBranchLookupDoesNotAllocateOneStringPerUnrelatedPackedRef()
    {
        using var root = TemporaryDirectory.Create("lovelygit-targeted-head-");
        var git = Directory.CreateDirectory(Path.Combine(root.Path, ".git")).FullName;
        var hash = new string('b', 40);
        PackedRefFixture.AddBranches(root.Path, hash, 100_000);
        const string target = "refs/heads/perf/branch-99999";
        File.WriteAllText(Path.Combine(git, "HEAD"), $"ref: {target}\n");

        var warm = await GitHeadReader.ReadAsync(git, git, GitObjectFormat.Sha1, default);
        Assert.Equal(hash, warm.Target?.Value);

        var before = GC.GetTotalAllocatedBytes(true);
        var started = Stopwatch.GetTimestamp();
        var head = await GitHeadReader.ReadAsync(git, git, GitObjectFormat.Sha1, default);
        var absent = await GitHeadReader.ResolveRefAsync(git, target + "-missing", GitObjectFormat.Sha1, default);
        var elapsed = Stopwatch.GetElapsedTime(started);
        var allocated = GC.GetTotalAllocatedBytes(true) - before;

        output.WriteLine($"PackedLookupMs={elapsed.TotalMilliseconds:F2}, AllocatedBytes={allocated:N0}");
        Assert.Equal("perf/branch-99999", head.BranchName);
        Assert.Equal(hash, head.Target?.Value);
        Assert.Null(absent);
        Assert.True(allocated < 400_000, $"Two lookups allocated {allocated:N0} bytes.");
    }
}
