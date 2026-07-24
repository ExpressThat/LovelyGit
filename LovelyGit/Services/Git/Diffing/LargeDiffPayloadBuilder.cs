using ExpressThat.LovelyGit.Services.Git.CommitGraph.Models;
using System.IO.Compression;
using System.Text;

namespace ExpressThat.LovelyGit.Services.Git.Diffing;

internal static class LargeDiffPayloadBuilder
{
    private const int CompressVirtualTextCharacters = 64_000;

    public static CommitFileDiffResponse BuildVirtualTextBytes(
        string commitHash,
        string path,
        string status,
        CommitDiffViewMode viewMode,
        string changeType,
        byte[] bytes)
    {
        return new CommitFileDiffResponse
        {
            CommitHash = commitHash,
            Path = path,
            Status = status,
            ViewMode = viewMode,
            HasDifferences = true,
            VirtualTextGzipBase64 = CompressBytes(bytes),
            VirtualTextEncoding = "gzip-base64:utf-8",
            VirtualChangeType = changeType,
            VirtualLineCount = TextLineCounter.Count(bytes),
        };
    }
    public static CommitFileDiffResponse Build(
        string commitHash,
        string path,
        string status,
        CommitDiffViewMode viewMode,
        bool ignoreWhitespace,
        string oldText,
        string newText,
        string? compressedSourceBundle = null)
    {
        if (oldText.Length == 0 && newText.Length > 0)
        {
            return BuildVirtualTextResponse(commitHash, path, status, viewMode, "Inserted", newText);
        }

        if (newText.Length == 0 && oldText.Length > 0)
        {
            return BuildVirtualTextResponse(commitHash, path, status, viewMode, "Deleted", oldText);
        }

        var model = LineDiffEngine.BuildUnaligned(oldText, newText, ignoreWhitespace);
        return ReferencedDiffPayloadBuilder.Build(
            commitHash,
            path,
            status,
            viewMode,
            model,
            oldText,
            newText,
            compressedSourceBundle);
    }

    private static CommitFileDiffResponse BuildVirtualTextResponse(
        string commitHash,
        string path,
        string status,
        CommitDiffViewMode viewMode,
        string changeType,
        string text)
    {
        var shouldCompress = ShouldCompress(text);
        return new CommitFileDiffResponse
        {
            CommitHash = commitHash,
            Path = path,
            Status = status,
            ViewMode = viewMode,
            HasDifferences = true,
            VirtualText = shouldCompress ? null! : text,
            VirtualTextGzipBase64 = shouldCompress ? CompressText(text) : null!,
            VirtualTextEncoding = shouldCompress ? "gzip-base64:utf-8" : null!,
            VirtualChangeType = changeType,
            VirtualLineCount = TextLineCounter.Count(text.AsSpan()),
        };
    }

    private static bool ShouldCompress(string text) => text.Length >= CompressVirtualTextCharacters;

    private static string CompressText(string text)
    {
        return CompressBytes(Encoding.UTF8.GetBytes(text));
    }

    private static string CompressBytes(ReadOnlySpan<byte> bytes)
    {
        using var output = new MemoryStream();
        using (var gzip = new GZipStream(output, CompressionLevel.Fastest, leaveOpen: true))
        {
            gzip.Write(bytes);
        }

        return Convert.ToBase64String(output.GetBuffer(), 0, (int)output.Length);
    }

}
