using ExpressThat.LovelyGit.Services.Git.CommitGraph;
using ExpressThat.LovelyGit.Services.Git.CommitGraph.Models;
using Xunit.Abstractions;

namespace LovelyGit.Tests.Git.CommitGraph;

[Collection(PerformanceTestCollection.Name)]
public sealed class CommitFileDiffRowPerformanceTests(ITestOutputHelper output)
{
    [Fact]
    public void RenderingBothViewsKeepsSpanListsIndependentAndAvoidsDiscardedLists()
    {
        const int count = 512;
        var text = string.Concat(Enumerable.Range(1, count).Select(i => $"line {i}\n"));
        var source = new CommitFileDiffService.CommitFileDiffSource
        {
            Status = "Modified",
            OldText = text,
            NewText = text.Replace("line 256\n", "line 256 updated\n", StringComparison.Ordinal),
        };
        (CommitFileDiffResponse Side, CommitFileDiffResponse Combined) Build() =>
            CommitFileDiffService.BuildResponsePairFromSource("abc", "sample.txt", source);

        _ = Build();
        var before = GC.GetAllocatedBytesForCurrentThread();
        var (side, combined) = Build();
        var bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        output.WriteLine($"PairBytes={bytes:N0}");
        Assert.Equal(count, side.Lines.Count);
        Assert.Equal(count + 1, combined.Lines.Count);
        Assert.Equal("line 256", side.Lines[255].OldText);
        Assert.Equal("line 256 updated", side.Lines[255].NewText);
        Assert.Equal("line 256", combined.Lines[255].Text);
        Assert.Equal("line 256 updated", combined.Lines[256].Text);
        Assert.NotEmpty(side.Lines[255].NewChangeSpans);
        Assert.Equal(side.Lines[255].NewChangeSpans, combined.Lines[256].ChangeSpans);
        Assert.NotSame(side.Lines[0].OldSyntaxSpans, side.Lines[0].NewSyntaxSpans);
        Assert.NotSame(side.Lines[0].ChangeSpans, side.Lines[1].ChangeSpans);
        Assert.NotSame(combined.Lines[0].OldChangeSpans, combined.Lines[1].OldChangeSpans);
        Assert.True(bytes < 430_000, $"Two views allocated {bytes:N0} bytes.");
    }
}
