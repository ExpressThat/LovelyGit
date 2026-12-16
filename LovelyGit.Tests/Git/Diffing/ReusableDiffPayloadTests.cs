using ExpressThat.LovelyGit.Services.Git.CommitGraph;
using ExpressThat.LovelyGit.Services.Git.CommitGraph.Models;
using ExpressThat.LovelyGit.Services.Git.Diffing;
using View = ExpressThat.LovelyGit.Services.Git.CommitGraph.Models.CommitDiffViewMode;

namespace LovelyGit.Tests.Git.Diffing;

public sealed class ReusableDiffPayloadTests
{
    [Fact]
    public void OnlyCompleteLayoutIndependentResponsesCanBeReused()
    {
        var response = Referenced();
        Assert.NotNull(ReusableDiffPayload.Capture(response));
        Assert.Null(ReusableDiffPayload.Capture(response with { IsBinary = true }));
        Assert.Null(ReusableDiffPayload.Capture(response with { IsTruncated = true }));
        Assert.Null(ReusableDiffPayload.Capture(response with { Lines = [new()] }));
        Assert.Null(ReusableDiffPayload.Capture(response with { CompactLineSchema = "tuple-v2" }));
        Assert.Null(ReusableDiffPayload.Capture(response with { CompactSourceSchema = "legacy" }));
        Assert.Null(ReusableDiffPayload.Capture(response with { CompactSourceBundleGzipBase64 = null! }));
        Assert.Null(ReusableDiffPayload.Capture(response with { VirtualText = "plain" }));
        Assert.Null(ReusableDiffPayload.Capture(response with { VirtualTextGzipBase64 = "other" }));
        Assert.Null(ReusableDiffPayload.Capture(new CommitFileDiffResponse { VirtualTextGzipBase64 = "other" }));
    }

    [Fact]
    public void RetainedByteLimitIncludesUtf16AndBothOverrideLists()
    {
        var response = new CommitFileDiffResponse
        {
            VirtualChangeType = "Inserted",
            VirtualTextEncoding = "gzip-base64:utf-8",
            VirtualTextGzipBase64 = new string('z', ReusableDiffPayload.MaximumBytes / 2 - 5),
            Path = "a",
            OldLineEndingOverrides = [1],
            NewLineEndingOverrides = [3],
        };
        Assert.NotNull(ReusableDiffPayload.Capture(response));
        Assert.Null(ReusableDiffPayload.Capture(response with { Path = "ab" }));
        response.NewLineEndingOverrides.Add(7);
        Assert.Null(ReusableDiffPayload.Capture(response));
    }

    [Fact]
    public void LateRenderCannotReplaceAnotherSourceOrRefillAClearedCache()
    {
        var first = new CommitDiffSourceKey(Guid.Empty, "repo", "hash", null, 0, null, "first");
        var second = first with { Path = "second" };
        var cache = new CommitFileDiffSourceCache();
        cache.Set(first, new() { OldText = "before", NewText = "after" });
        cache.SetRendered(first, true, Referenced());
        Assert.Null(cache.GetRendered(first, View.Combined, false));
        Assert.Equal(View.Combined, cache.GetRendered(first, View.Combined, true)?.ViewMode);
        cache.Set(second, new() { OldText = "other", NewText = "different" });
        Assert.Null(cache.GetRendered(first, View.Combined, true));
        Assert.Null(cache.GetRendered(second, View.Combined, true));

        cache.SetRendered(second, false, Referenced() with { Path = "second" });
        cache.SetRendered(first, true, Referenced());
        var result = cache.GetRendered(second, View.SideBySide, false);
        Assert.Equal("second", result?.Path);
        cache.Clear();
        cache.SetRendered(second, false, Referenced());
        Assert.Null(cache.GetRendered(second, View.SideBySide, false));
    }

    private static CommitFileDiffResponse Referenced() => new()
    {
        CompactLineSchema = ReferencedDiffPayloadBuilder.LineSchema,
        CompactSourceSchema = ReferencedDiffPayloadBuilder.SourceSchema,
        CompactSourceBundleGzipBase64 = "source",
        CompactLinesGzipBase64 = "rows",
    };
}
