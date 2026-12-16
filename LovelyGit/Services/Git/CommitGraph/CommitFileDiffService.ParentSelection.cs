using ExpressThat.LovelyGit.Services.Git.CommitGraph.Models;

namespace ExpressThat.LovelyGit.Services.Git.CommitGraph;

internal sealed partial class CommitFileDiffService
{
    public Task<CommitFileDiffResponse> GetCommitFileDiffAsync(
        Guid repositoryId,
        string repositoryPath,
        string commitHash,
        int parentIndex,
        string path,
        CommitDiffViewMode viewMode,
        bool ignoreWhitespace,
        CancellationToken cancellationToken) =>
        GetCommitFileDiffAsync(repositoryId, repositoryPath, commitHash, parentIndex, path, null,
            viewMode, ignoreWhitespace, cancellationToken);

    public Task<CommitFileDiffResponse> GetCommitFileDiffAsync(
        Guid repositoryId,
        string repositoryPath,
        string commitHash,
        int parentIndex,
        string path,
        string? oldPath,
        CommitDiffViewMode viewMode,
        bool ignoreWhitespace,
        CancellationToken cancellationToken) =>
        ReadDiffAsync(new CommitDetailsSource(repositoryPath),
            new(repositoryId, commitHash, path, viewMode, ignoreWhitespace, oldPath),
            parentIndex, null, cancellationToken);

    public Task<CommitFileDiffResponse> GetCommitComparisonFileDiffAsync(
        string repositoryPath,
        string commitHash,
        string comparisonCommitHash,
        string path,
        CommitDiffViewMode viewMode,
        bool ignoreWhitespace,
        CancellationToken cancellationToken) =>
        GetCommitComparisonFileDiffAsync(repositoryPath, commitHash, comparisonCommitHash,
            path, null, viewMode, ignoreWhitespace, cancellationToken);

    public Task<CommitFileDiffResponse> GetCommitComparisonFileDiffAsync(
        string repositoryPath,
        string commitHash,
        string comparisonCommitHash,
        string path,
        string? oldPath,
        CommitDiffViewMode viewMode,
        bool ignoreWhitespace,
        CancellationToken cancellationToken) =>
        ReadDiffAsync(new CommitDetailsSource(repositoryPath),
            new(Guid.Empty, commitHash, path, viewMode, ignoreWhitespace, oldPath),
            0, comparisonCommitHash, cancellationToken);

    internal async Task<CommitFileDiffResponse> ReadDiffAsync(
        CommitDetailsSource checkout,
        CommitDiffKey key,
        int parentIndex,
        string? comparisonCommitHash,
        CancellationToken token)
    {
        if (parentIndex < 0) throw new ArgumentOutOfRangeException(nameof(parentIndex));
        token.ThrowIfCancellationRequested();
        if (_persistentCache == null || comparisonCommitHash != null
            || !CommitFileDiffCachingPolicy.CanUsePersistentCache(parentIndex, key.IgnoreWhitespace))
        {
            return await BuildCommitFileDiffAsync(checkout, key, comparisonCommitHash, parentIndex, token)
                .ConfigureAwait(false);
        }

        var savedBeforeRead = Volatile.Read(ref _completedSaves);
        var cached = await TryGetCachedDiffAsync(key, checkout, token).ConfigureAwait(false);
        if (cached != null) return cached;

        var gate = GetBuildGate(key);
        var entered = false;
        try
        {
            await gate.Semaphore.WaitAsync(token).ConfigureAwait(false);
            entered = true;
            // Only retry a miss if a save could have overtaken the initial read.
            // Check pending first so a save completing here cannot escape both checks.
            if (TryGetPendingDiff(key, out var pending))
            {
                await checkout.VerifyAsync(token).ConfigureAwait(false);
                return pending;
            }
            if (savedBeforeRead != Volatile.Read(ref _completedSaves))
            {
                cached = await TryGetCachedDiffAsync(key, checkout, token).ConfigureAwait(false);
                if (cached != null) return cached;
            }

            var response = await BuildCommitFileDiffAsync(checkout, key, null, 0, token).ConfigureAwait(false);
            if (CommitFileDiffCachingPolicy.ShouldPersist(response))
            {
                QueueDiffPersistence(key, response, token);
            }
            return response;
        }
        finally
        {
            if (entered) gate.Semaphore.Release();
            ReleaseBuildGate(key, gate);
        }
    }
}
