using System.Diagnostics;
using System.Text;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using ExpressThat.LovelyGit.Services.Git.WorkingTree.Models;
using Xunit.Abstractions;

namespace LovelyGit.Tests.Git.WorkingTree;

[Collection(PerformanceTestCollection.Name)]
public sealed class PartialStagePerformanceTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PrepareLineFromLargeDiff(bool untracked)
    {
        var text = new StringBuilder();
        for (var i = 1; i <= 20_000; i++) text.Append("tracked line ").Append(i).Append('\n');
        var before = untracked ? "" : text.ToString();
        var after = text.Replace("tracked line 19000\n", "selected 19000\n").ToString();
        var line = new WorkingTreePatchLine
        {
            ChangeType = untracked ? "Inserted" : "Modified",
            OldLineNumber = untracked ? null : 19_000,
            OldText = untracked ? "" : "tracked line 19000",
            NewLineNumber = 19_000,
            NewText = "selected 19000",
        };
        byte[] Build()
        {
            var result = new PartialStageSelection([line]).Apply(before, after, false, default);
            return PartialStagePatch.Build("file.txt", before, result, null, null);
        }

        Build();
        var start = Stopwatch.GetTimestamp();
        var allocated = GC.GetAllocatedBytesForCurrentThread();
        var patch = Build();
        allocated = GC.GetAllocatedBytesForCurrentThread() - allocated;
        var elapsed = Stopwatch.GetElapsedTime(start);
        output.WriteLine($"ElapsedMs={elapsed.TotalMilliseconds:F2} Allocated={allocated:N0} Patch={patch.Length:N0}");
        var content = Encoding.UTF8.GetString(patch);
        Assert.EndsWith(untracked ? "+selected 19000\n" : "tracked line 20000\n", content);
        Assert.Contains("+selected 19000\n", content);
        Assert.True(allocated < (untracked ? 64_000 : 4_500_000), $"Patch allocated {allocated:N0} bytes.");
    }
}
