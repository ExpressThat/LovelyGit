using ExpressThat.LovelyGit.Services.Git.CommitGraph.Models;
using ExpressThat.LovelyGit.Services.Git.Diffing;

namespace ExpressThat.LovelyGit.Services.Git.CommitGraph;

internal sealed partial class CommitFileDiffService
{
    private async ValueTask<CommitFileDiffResponse?> TryGetCachedDiffAsync(
        CommitDiffKey key, CommitDetailsSource checkout, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (TryGetPendingDiff(key, out var pending))
        {
            await checkout.VerifyAsync(token).ConfigureAwait(false);
            return pending;
        }

        CommitFileDiffResponse? cached;
        try
        {
            cached = await _persistentCache!.GetAsync(key, token).ConfigureAwait(false);
        }
        catch when (!token.IsCancellationRequested)
        {
            // A temporary cache read failure says nothing about other files in the commit.
            cached = null;
        }

        await checkout.VerifyAsync(token).ConfigureAwait(false);
        if (cached == null) return null;
        if (cached.CommitHash != key.CommitHash || cached.Path != key.Path || cached.ViewMode != key.ViewMode
            || !IsValidCachedDiff(cached))
        {
            await DropInvalidEntryAsync(key, token).ConfigureAwait(false);
            return null;
        }

        var expandedLineCount = cached.Lines.Count;
        CompactDiffPayloadBuilder.CompactIfUseful(cached);
        token.ThrowIfCancellationRequested();
        if (!CommitFileDiffCachingPolicy.ShouldPersist(cached))
        {
            await DropInvalidEntryAsync(key, token).ConfigureAwait(false);
            return null;
        }
        if (expandedLineCount > 0 && cached.Lines.Count == 0)
        {
            QueueDiffPersistence(key, cached, token);
        }
        return cached;
    }

    private async Task DropInvalidEntryAsync(CommitDiffKey key, CancellationToken token)
    {
        try
        {
            await RemovePersistentDiffAsync(key, token).ConfigureAwait(false);
        }
        catch when (!token.IsCancellationRequested)
        {
            // A failed eviction must not prevent a native rebuild.
        }
    }
}
