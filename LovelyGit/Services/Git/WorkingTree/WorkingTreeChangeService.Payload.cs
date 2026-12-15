using System.Security.Cryptography;
using ExpressThat.LovelyGit.Services.Git.CommitGraph.Models;
using ExpressThat.LovelyGit.Services.Git.Diffing;
using ExpressThat.LovelyGit.Services.Git.WorkingTree.Models;

namespace ExpressThat.LovelyGit.Services.Git.WorkingTree;

internal sealed partial class WorkingTreeChangeService
{
    private sealed record RenderedDiff(
        string Checkout, WorkingTreeChangeGroup Group, string Path, string Status,
        bool IgnoreWhitespace, byte[] Digests, ReusableDiffPayload Payload);

    private RenderedDiff? _lastDiff;

    private CommitFileDiffResponse RenderWorkingDiff(
        string checkout,
        WorkingTreeChangeGroup group,
        string path,
        string status,
        CommitDiffViewMode viewMode,
        bool ignoreWhitespace,
        byte[] oldBytes,
        byte[] newBytes,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var previous = Volatile.Read(ref _lastDiff);
        var length = (long)oldBytes.Length + newBytes.Length;
        var candidate = length is >= 64_000 and <= 16 * 1024 * 1024;
        Span<byte> digests = stackalloc byte[2 * SHA256.HashSizeInBytes];
        var hashed = false;
        if (candidate && previous != null && previous.Checkout == checkout && previous.Group == group &&
            previous.Path == path && previous.Status == status && previous.IgnoreWhitespace == ignoreWhitespace)
        {
            // Worktree paths and timestamps can survive an editor save, Git reset or stage.
            // Keep separate digests so moving bytes between sides cannot preserve a key.
            HashSides(oldBytes, newBytes, digests);
            hashed = true;
            cancellationToken.ThrowIfCancellationRequested();
            if (digests.SequenceEqual(previous.Digests)) return previous.Payload.ForView(viewMode);
        }

        var response = BuildDiffResponse("WORKTREE", path, status, viewMode, ignoreWhitespace, oldBytes, newBytes);
        cancellationToken.ThrowIfCancellationRequested();
        RenderedDiff? next = null;
        if (candidate && ReusableDiffPayload.Capture(response) is { } payload)
        {
            if (!hashed) HashSides(oldBytes, newBytes, digests);
            cancellationToken.ThrowIfCancellationRequested();
            next = new RenderedDiff(checkout, group, path, status, ignoreWhitespace, digests.ToArray(), payload);
        }

        // Concurrent reads may finish out of order. Publish the key and payload together.
        Interlocked.CompareExchange(ref _lastDiff, next, previous);
        return response;
    }

    private static void HashSides(byte[] oldBytes, byte[] newBytes, Span<byte> destination)
    {
        SHA256.HashData(oldBytes, destination);
        SHA256.HashData(newBytes, destination[SHA256.HashSizeInBytes..]);
    }
}
