using ExpressThat.LovelyGit.Services.Git.CommitGraph.Models;
using ExpressThat.LovelyGit.Services.Git.Diffing;

namespace ExpressThat.LovelyGit.Services.Git.CommitGraph;

internal sealed partial class CommitFileDiffService
{
    private async Task BuildAndCacheMissingDiffPairAsync(
        CommitDetailsSource checkout,
        CommitDiffKey sideKey,
        CommitDiffKey combinedKey,
        CommitFileDiffSource source,
        CancellationToken token)
    {
        var sideGate = GetBuildGate(sideKey);
        var combinedGate = GetBuildGate(combinedKey);
        var sideEntered = false;
        var combinedEntered = false;
        try
        {
            await sideGate.Semaphore.WaitAsync(token).ConfigureAwait(false);
            sideEntered = true;
            await combinedGate.Semaphore.WaitAsync(token).ConfigureAwait(false);
            combinedEntered = true;

            var side = await TryGetCachedDiffAsync(sideKey, checkout, token).ConfigureAwait(false);
            var combined = await TryGetCachedDiffAsync(combinedKey, checkout, token).ConfigureAwait(false);
            if (side != null && combined != null) return;

            if (side == null && combined == null)
            {
                (side, combined) = BuildResponsePairFromSource(sideKey.CommitHash, sideKey.Path, source);
                await SavePreparedResponseAsync(checkout, sideKey, side, token).ConfigureAwait(false);
                await SavePreparedResponseAsync(checkout, combinedKey, combined, token).ConfigureAwait(false);
                return;
            }

            var missing = side == null ? sideKey : combinedKey;
            var response = BuildResponseFromSource(missing.CommitHash, missing.Path, missing.ViewMode, false, source);
            await SavePreparedResponseAsync(checkout, missing, response, token).ConfigureAwait(false);
        }
        finally
        {
            if (combinedEntered) combinedGate.Semaphore.Release();
            if (sideEntered) sideGate.Semaphore.Release();
            ReleaseBuildGate(combinedKey, combinedGate);
            ReleaseBuildGate(sideKey, sideGate);
        }
    }

    private async Task SavePreparedResponseAsync(
        CommitDetailsSource checkout, CommitDiffKey key, CommitFileDiffResponse response, CancellationToken token)
    {
        if (!CommitFileDiffCachingPolicy.ShouldPersist(response)) return;
        await checkout.VerifyAsync(token).ConfigureAwait(false);
        await SavePersistentDiffAsync(key, response, token).ConfigureAwait(false);
    }

    internal static (CommitFileDiffResponse SideBySide, CommitFileDiffResponse Combined)
        BuildResponsePairFromSource(
            string commitHash,
            string path,
            CommitFileDiffSource source)
    {
        if (source.IsBinary
            || DiffInputGuard.ShouldUseVirtualText(source.OldText, source.NewText)
            || DiffInputGuard.ShouldUseFastDiff(source.OldText, source.NewText))
        {
            var side = BuildResponseFromSource(
                commitHash, path, CommitDiffViewMode.SideBySide, false, source);
            return (side, side with { ViewMode = CommitDiffViewMode.Combined });
        }

        var uncompressedSide = ApplyFinalNewlineMetadata(
            BuildSideBySideResponse(
                commitHash,
                path,
                source.Status,
                source.OldText,
                source.NewText,
                source.Language,
                ignoreWhitespace: false),
            source);
        var uncompressedCombined = BuildCombinedFromSideBySide(uncompressedSide);
        return (
            CompactDiffPayloadBuilder.CompactIfUseful(uncompressedSide),
            CompactDiffPayloadBuilder.CompactIfUseful(uncompressedCombined));
    }

    private static CommitFileDiffResponse BuildCombinedFromSideBySide(
        CommitFileDiffResponse side)
    {
        var lines = new List<CommitFileDiffLine>(side.Lines.Count * 2);
        foreach (var line in side.Lines)
        {
            if (line.ChangeType == "Unchanged")
            {
                lines.Add(new CommitFileDiffLine
                {
                    OldLineNumber = line.OldLineNumber,
                    NewLineNumber = line.NewLineNumber,
                    Text = line.OldText,
                    ChangeType = "Unchanged",
                    SyntaxSpans = line.OldSyntaxSpans,
                });
                continue;
            }

            if (line.OldLineNumber.HasValue)
            {
                lines.Add(new CommitFileDiffLine
                {
                    OldLineNumber = line.OldLineNumber,
                    Text = line.OldText,
                    ChangeType = "Deleted",
                    SyntaxSpans = line.OldSyntaxSpans,
                    ChangeSpans = line.OldChangeSpans,
                });
            }

            if (line.NewLineNumber.HasValue)
            {
                lines.Add(new CommitFileDiffLine
                {
                    NewLineNumber = line.NewLineNumber,
                    Text = line.NewText,
                    ChangeType = "Inserted",
                    SyntaxSpans = line.NewSyntaxSpans,
                    ChangeSpans = line.NewChangeSpans,
                });
            }
        }

        return side with
        {
            ViewMode = CommitDiffViewMode.Combined,
            Lines = lines,
        };
    }
}
