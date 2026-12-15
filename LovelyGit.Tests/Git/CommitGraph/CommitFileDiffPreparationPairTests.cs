using System.Text.Json;
using ColorCode;
using ExpressThat.LovelyGit.Services.Git.CommitGraph;
using ExpressThat.LovelyGit.Services.Git.CommitGraph.Models;
using Xunit.Abstractions;

namespace LovelyGit.Tests.Git.CommitGraph;

public sealed class CommitFileDiffPreparationPairTests(ITestOutputHelper output)
{
    [Fact]
    public void Pair_matches_independently_rendered_views()
    {
        var source = Source(
            "alpha\nbefore value\nremoved\ntail\n",
            "alpha\nafter value\ninserted\ntail\nextra\n") with
        {
            Language = Languages.CSharp,
        };

        var expectedSide = Build(source, CommitDiffViewMode.SideBySide);
        var expectedCombined = Build(source, CommitDiffViewMode.Combined);
        var pair = CommitFileDiffService.BuildResponsePairFromSource("abc123", "sample.txt", source);

        Assert.Equal(JsonSerializer.Serialize(expectedSide), JsonSerializer.Serialize(pair.SideBySide));
        Assert.Equal(JsonSerializer.Serialize(expectedCombined), JsonSerializer.Serialize(pair.Combined));
    }

    [Fact]
    public void Pair_reuses_virtual_payload_for_large_added_file()
    {
        var source = Source(string.Empty, new string('x', 80_000));

        var pair = CommitFileDiffService.BuildResponsePairFromSource("abc123", "large.txt", source);

        Assert.Equal(CommitDiffViewMode.SideBySide, pair.SideBySide.ViewMode);
        Assert.Equal(CommitDiffViewMode.Combined, pair.Combined.ViewMode);
        Assert.Same(
            pair.SideBySide.VirtualTextGzipBase64,
            pair.Combined.VirtualTextGzipBase64);
        Assert.False(pair.SideBySide.OldMissingFinalNewline);
        Assert.True(pair.SideBySide.NewMissingFinalNewline);
    }

    [Theory]
    [InlineData("before\n", "after", false, true)]
    [InlineData("before", "after\n", true, false)]
    [InlineData("before", "after", true, true)]
    [InlineData("", "", false, false)]
    public void Responses_report_missing_final_newlines_without_scanning_rendered_rows(
        string oldText,
        string newText,
        bool expectedOld,
        bool expectedNew)
    {
        var source = Source(oldText, newText);

        var pair = CommitFileDiffService.BuildResponsePairFromSource(
            "abc123",
            "sample.txt",
            source);

        Assert.Equal(expectedOld, pair.SideBySide.OldMissingFinalNewline);
        Assert.Equal(expectedNew, pair.SideBySide.NewMissingFinalNewline);
        Assert.Equal(expectedOld, pair.Combined.OldMissingFinalNewline);
        Assert.Equal(expectedNew, pair.Combined.NewMissingFinalNewline);
    }

    [Fact]
    public void Binary_responses_never_claim_text_newline_state()
    {
        var source = Source("before", "after") with { IsBinary = true };

        var response = Build(source, CommitDiffViewMode.SideBySide);

        Assert.False(response.OldMissingFinalNewline);
        Assert.False(response.NewMissingFinalNewline);
    }

    [Fact]
    public void Compact_response_keeps_final_newline_metadata_outside_the_payload()
    {
        var source = Source(
            string.Concat(Enumerable.Repeat("before\n", 800)),
            string.Concat(Enumerable.Repeat("after\n", 799)) + "after");

        var response = Build(source, CommitDiffViewMode.SideBySide);

        Assert.NotEmpty(response.CompactLinesGzipBase64);
        Assert.False(response.OldMissingFinalNewline);
        Assert.True(response.NewMissingFinalNewline);
    }

    [Fact]
    [Trait("Category", "Performance")]
    public void Pair_allocates_less_than_two_independent_renders()
    {
        var source = Source(BuildText("before"), BuildText("after"));
        _ = CommitFileDiffService.BuildResponsePairFromSource("abc123", "sample.txt", source);
        _ = Build(source, CommitDiffViewMode.SideBySide);
        _ = Build(source, CommitDiffViewMode.Combined);

        var independentBytes = MeasureIndependent(source);
        var pairBytes = MeasurePair(source);
        output.WriteLine(
            "Paired preparation: {0:N0} bytes; independent preparation: {1:N0} bytes.",
            pairBytes,
            independentBytes);

        Assert.True(
            pairBytes < independentBytes,
            $"Expected paired preparation to allocate less; pair={pairBytes:N0}, independent={independentBytes:N0}.");
    }

    private static CommitFileDiffService.CommitFileDiffSource Source(
        string oldText,
        string newText) => new()
        {
            Status = "Modified",
            OldText = oldText,
            NewText = newText,
        };

    private static CommitFileDiffResponse Build(
        CommitFileDiffService.CommitFileDiffSource source,
        CommitDiffViewMode mode) => CommitFileDiffService.BuildResponseFromSource(
            "abc123",
            "sample.txt",
            mode,
            ignoreWhitespace: false,
            source);

    private static string BuildText(string changed)
    {
        var lines = Enumerable.Range(0, 500)
            .Select(index => index % 20 == 0 ? $"{changed} {index}" : $"stable line {index}");
        return string.Join('\n', lines);
    }

    private static long MeasureIndependent(CommitFileDiffService.CommitFileDiffSource source)
    {
        var before = GC.GetAllocatedBytesForCurrentThread();
        var side = Build(source, CommitDiffViewMode.SideBySide);
        var combined = Build(source, CommitDiffViewMode.Combined);
        GC.KeepAlive(side);
        GC.KeepAlive(combined);
        return GC.GetAllocatedBytesForCurrentThread() - before;
    }

    private static long MeasurePair(CommitFileDiffService.CommitFileDiffSource source)
    {
        var before = GC.GetAllocatedBytesForCurrentThread();
        var pair = CommitFileDiffService.BuildResponsePairFromSource("abc123", "sample.txt", source);
        GC.KeepAlive(pair.SideBySide);
        GC.KeepAlive(pair.Combined);
        return GC.GetAllocatedBytesForCurrentThread() - before;
    }
}
