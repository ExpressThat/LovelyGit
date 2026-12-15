using ExpressThat.LovelyGit.Services.Git.CommitGraph.Models;

namespace ExpressThat.LovelyGit.Services.Git.Diffing;

// Only the referenced row schema and single-sided virtual text encode both layouts.
// Explicit and tuple-v2 rows are already laid out for a particular view.
internal sealed class ReusableDiffPayload
{
    internal const int MaximumBytes = 2 * 1024 * 1024;
    private readonly CommitFileDiffResponse _snapshot;

    private ReusableDiffPayload(CommitFileDiffResponse response)
    {
        _snapshot = Copy(response, response.ViewMode);
    }

    public static ReusableDiffPayload? Capture(CommitFileDiffResponse response)
    {
        if (response.IsBinary || response.IsTruncated || response.Lines.Count != 0 ||
            !string.IsNullOrEmpty(response.VirtualText)) return null;

        var referenced = string.IsNullOrEmpty(response.VirtualTextGzipBase64) &&
            response.CompactLineSchema == ReferencedDiffPayloadBuilder.LineSchema &&
            response.CompactSourceSchema == ReferencedDiffPayloadBuilder.SourceSchema &&
            !string.IsNullOrEmpty(response.CompactSourceBundleGzipBase64) &&
            !string.IsNullOrEmpty(response.CompactLinesGzipBase64);
        var singleSide = string.IsNullOrEmpty(response.CompactLineSchema) &&
            string.IsNullOrEmpty(response.CompactLinesGzipBase64) &&
            string.IsNullOrEmpty(response.CompactSourceBundleGzipBase64) &&
            response.VirtualChangeType is "Inserted" or "Deleted" &&
            response.VirtualTextEncoding == "gzip-base64:utf-8" &&
            !string.IsNullOrEmpty(response.VirtualTextGzipBase64);
        if (!referenced && !singleSide) return null;

        var characters = (long)response.Path.Length + (response.CompactLinesGzipBase64?.Length ?? 0)
            + (response.CompactSourceBundleGzipBase64?.Length ?? 0)
            + (response.VirtualTextGzipBase64?.Length ?? 0);
        var overrides = (long)response.OldLineEndingOverrides.Count + response.NewLineEndingOverrides.Count;
        return characters * sizeof(char) + overrides * sizeof(int) <= MaximumBytes
            ? new ReusableDiffPayload(response)
            : null;
    }

    public CommitFileDiffResponse ForView(CommitDiffViewMode viewMode) => Copy(_snapshot, viewMode);

    private static CommitFileDiffResponse Copy(CommitFileDiffResponse source, CommitDiffViewMode mode) =>
        source with
        {
            ViewMode = mode,
            Lines = [],
            OldLineEndingOverrides = [.. source.OldLineEndingOverrides],
            NewLineEndingOverrides = [.. source.NewLineEndingOverrides],
        };
}
