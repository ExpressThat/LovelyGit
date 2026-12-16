using ExpressThat.LovelyGit.Services.Git.CommitGraph.Models;

namespace ExpressThat.LovelyGit.Services.Git.CommitGraph;

internal sealed partial class CommitFileDiffService
{
    private const int MaxPendingDiffs = 8;
    private readonly object _pendingDiffsLock = new();
    private readonly Dictionary<CommitDiffKey, PendingDiff> _pendingDiffs = new();
    private readonly SemaphoreSlim _persistenceGate = new(1, 1);
    private long _completedSaves;

    private bool TryGetPendingDiff(CommitDiffKey key, out CommitFileDiffResponse response)
    {
        lock (_pendingDiffsLock)
        {
            if (_pendingDiffs.TryGetValue(key, out var pending))
            {
                response = pending.Response;
                return true;
            }
        }

        response = null!;
        return false;
    }

    private void QueueDiffPersistence(
        CommitDiffKey key, CommitFileDiffResponse response, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var pending = new PendingDiff(response);
        lock (_pendingDiffsLock)
        {
            if (_pendingDiffs.ContainsKey(key) || _pendingDiffs.Count >= MaxPendingDiffs)
            {
                return;
            }

            _pendingDiffs.Add(key, pending);
        }

        _ = PersistPendingDiffAsync(key, pending);
    }

    private async Task PersistPendingDiffAsync(CommitDiffKey key, PendingDiff pending)
    {
        await Task.Yield();
        try
        {
            await SavePersistentDiffAsync(key, pending.Response, CancellationToken.None).ConfigureAwait(false);
        }
        catch
        {
        }
        finally
        {
            lock (_pendingDiffsLock)
            {
                if (_pendingDiffs.TryGetValue(key, out var active)
                    && ReferenceEquals(active, pending))
                {
                    _pendingDiffs.Remove(key);
                }
            }
        }
    }

    private async Task SavePersistentDiffAsync(
        CommitDiffKey key, CommitFileDiffResponse response, CancellationToken cancellationToken)
    {
        await _persistenceGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await _persistentCache!.SaveAsync(key, response, cancellationToken).ConfigureAwait(false);
            Interlocked.Increment(ref _completedSaves);
        }
        finally
        {
            _persistenceGate.Release();
        }
    }

    private async Task RemovePersistentDiffAsync(CommitDiffKey key, CancellationToken cancellationToken)
    {
        await _persistenceGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await _persistentCache!.RemoveAsync(key, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _persistenceGate.Release();
        }
    }

    private async Task ClearPersistentDiffsAsync(
        Guid repositoryId,
        string commitHash,
        CancellationToken cancellationToken)
    {
        await _persistenceGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await _persistentCache!.ClearAsync(repositoryId, commitHash, cancellationToken)
                .ConfigureAwait(false);
        }
        finally
        {
            _persistenceGate.Release();
        }
    }

    private sealed record PendingDiff(CommitFileDiffResponse Response);
}
