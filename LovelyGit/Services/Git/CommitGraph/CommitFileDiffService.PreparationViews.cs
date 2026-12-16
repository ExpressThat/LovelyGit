using ExpressThat.LovelyGit.Services.Git.CommitGraph.Models;

namespace ExpressThat.LovelyGit.Services.Git.CommitGraph;

internal sealed partial class CommitFileDiffService
{
    private async Task SaveMissingViewModesAsync(
        Guid repositoryId,
        CommitDetailsSource checkout,
        string commitHash,
        string path,
        string? oldPath,
        CancellationToken token)
    {
        var side = new CommitDiffKey(repositoryId, commitHash, path, CommitDiffViewMode.SideBySide, false, oldPath);
        var combined = side with { ViewMode = CommitDiffViewMode.Combined };
        var hasSide = await HasCachedViewAsync(side, token).ConfigureAwait(false);
        var hasCombined = await HasCachedViewAsync(combined, token).ConfigureAwait(false);
        if (hasSide && hasCombined) return;

        await checkout.VerifyAsync(token).ConfigureAwait(false);
        var source = await BuildCommitFileDiffSourceAsync(
                checkout, commitHash, null, 0, path, side.OldPath, token)
            .ConfigureAwait(false);
        if (!source.IsBinary
            && !CommitFileDiffPreparationPolicy.CanPersistPreparedText(source.OldText, source.NewText))
        {
            return;
        }

        if (!hasSide && !hasCombined)
        {
            await BuildAndCacheMissingDiffPairAsync(checkout, side, combined, source, token).ConfigureAwait(false);
            return;
        }

        var missing = hasSide ? combined : side;
        var gate = GetBuildGate(missing);
        var entered = false;
        try
        {
            await gate.Semaphore.WaitAsync(token).ConfigureAwait(false);
            entered = true;
            if (await TryGetCachedDiffAsync(missing, checkout, token).ConfigureAwait(false) != null) return;
            var response = BuildResponseFromSource(commitHash, path, missing.ViewMode, false, source);
            await SavePreparedResponseAsync(checkout, missing, response, token).ConfigureAwait(false);
        }
        finally
        {
            if (entered) gate.Semaphore.Release();
            ReleaseBuildGate(missing, gate);
        }
    }

    private Task<bool> HasCachedViewAsync(CommitDiffKey key, CancellationToken token) =>
        TryGetPendingDiff(key, out _) ? Task.FromResult(true) : _persistentCache!.HasAsync(key, token);
}
