using ExpressThat.LovelyGit.Services.Data.Models;
using ExpressThat.LovelyGit.Services.Data.Repositorys;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.WorkingTree.Models;
using ExpressThat.LovelyGit.Services.NativeMessaging;
using System.Buffers;
using System.Diagnostics;

namespace ExpressThat.LovelyGit.Services.Git.WorkingTree;

internal sealed partial class WorkingTreeWatcherService : IDisposable
{
    private void QueueInvalidation(WorkingTreeChangedFile? observedChange = null, object? source = null)
    {
        lock (_lock)
        {
            if (_disposed || _activeRepositoryId == null ||
                (source is FileSystemWatcher watcher && !_watchers.Contains(watcher)))
            {
                return;
            }

            if (observedChange != null)
            {
                if (ShouldSuppressObservedChange(observedChange))
                {
                    return;
                }
                AddPendingObservedChange(observedChange);
            }
            _workTreeDebounceTimer.Change(WorkTreeDebounceDelay, Timeout.InfiniteTimeSpan);
        }
    }

    private void SendInvalidation()
    {
        WorkingTreeChangedNotification notification;
        lock (_lock)
        {
            if (_disposed || _activeRepositoryId == null || _notificationsSuppressed)
            {
                return;
            }

            notification = new WorkingTreeChangedNotification
            {
                RepositoryId = _activeRepositoryId.Value,
                Generation = unchecked(++_generation),
                ObservedChanges = _pendingObservedChangesOverflowed
                    ? []
                    : [.. _pendingObservedChanges],
            };
            if (!_pendingObservedChangesOverflowed)
            {
                var timestamp = Stopwatch.GetTimestamp();
                foreach (var change in _pendingObservedChanges)
                {
                    RememberRecentObservedChange(change, timestamp);
                }
            }
            _pendingObservedChanges.Clear();
            _pendingObservedChangesOverflowed = false;
        }

        _nativeMessaging.Send(
            NativeMessageType.WorkingTreeChanged,
            notification,
            NativeMessagingJsonContext.Default.NativeMessageResponseWorkingTreeChangedNotification);
    }

    private void AddPendingObservedChange(WorkingTreeChangedFile change)
    {
        _pendingObservedChangesOverflowed = AccumulatePendingObservedChange(
            _pendingObservedChanges,
            _pendingObservedChangesOverflowed,
            change);
    }

    internal static bool AccumulatePendingObservedChange(
        List<WorkingTreeChangedFile> pendingChanges,
        bool overflowed,
        WorkingTreeChangedFile change)
    {
        if (overflowed) return true;
        MergePendingObservedChange(pendingChanges, change);
        if (pendingChanges.Count <= MaximumOptimisticObservedChanges) return false;
        pendingChanges.Clear();
        return true;
    }

    internal static void MergePendingObservedChange(
        List<WorkingTreeChangedFile> pendingChanges,
        WorkingTreeChangedFile change)
    {
        for (var index = pendingChanges.Count - 1; index >= 0; index--)
        {
            var pending = pendingChanges[index];
            if (!string.Equals(pending.Path, change.Path, StringComparison.Ordinal))
            {
                continue;
            }

            if (pending.Status == "Added" && change.Status == "Modified")
            {
                return;
            }

            pendingChanges.RemoveAt(index);
        }

        pendingChanges.Add(change);
    }

    private void QueueGraphInvalidation(object source)
    {
        CancellationTokenSource cancellation;
        CancellationToken token;
        lock (_lock)
        {
            if (_disposed || _activeRepositoryId == null || _notificationsSuppressed ||
                source is not FileSystemWatcher watcher || !_watchers.Contains(watcher))
            {
                return;
            }

            _graphDebounceCancellation?.Cancel();
            _graphDebounceCancellation?.Dispose();
            _graphDebounceCancellation = new CancellationTokenSource();
            cancellation = _graphDebounceCancellation;
            token = cancellation.Token;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(GraphDebounceDelay, token).ConfigureAwait(false);
                await SendGraphInvalidationAsync(cancellation).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
        }, CancellationToken.None);
    }

    private async Task SendGraphInvalidationAsync(CancellationTokenSource cancellation)
    {
        string? gitDirectory;
        lock (_lock)
        {
            if (_disposed || _activeRepositoryId == null || !ReferenceEquals(_graphDebounceCancellation, cancellation))
            {
                return;
            }

            gitDirectory = _activeGitDirectory;
        }

        if (string.IsNullOrEmpty(gitDirectory))
        {
            return;
        }

        var nextSnapshot = ComputeCommitGraphSnapshot(gitDirectory);
        CommitGraphChangedNotification notification;
        lock (_lock)
        {
            if (_disposed || _activeRepositoryId == null || !ReferenceEquals(_graphDebounceCancellation, cancellation))
            {
                return;
            }

            if (_commitGraphSnapshot == nextSnapshot)
            {
                return;
            }

            _commitGraphSnapshot = nextSnapshot;
            notification = new CommitGraphChangedNotification
            {
                RepositoryId = _activeRepositoryId.Value,
                Generation = unchecked(++_graphGeneration),
            };
        }

        _nativeMessaging.Send(
            NativeMessageType.CommitGraphChanged,
            notification,
            NativeMessagingJsonContext.Default.NativeMessageResponseCommitGraphChangedNotification);

        await Task.CompletedTask.ConfigureAwait(false);
    }

    private void StopActiveWatchers()
    {
        lock (_lock)
        {
            StopActiveWatchersCore();
        }
    }

    private void StopActiveWatchersCore()
    {
        if (_location != null)
        {
            _location.Metadata?.Dispose();
            _location.Metadata = null;
        }
        _notificationsSuppressed = false;
        _workTreeDebounceTimer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        _graphDebounceCancellation?.Cancel();
        _graphDebounceCancellation?.Dispose();
        _graphDebounceCancellation = null;
        _workTreePollCancellation?.Cancel();
        _workTreePollCancellation?.Dispose();
        _workTreePollCancellation = null;
        foreach (var watcher in _watchers)
        {
            watcher.EnableRaisingEvents = false;
            watcher.Changed -= OnFileChanged;
            watcher.Created -= OnFileChanged;
            watcher.Deleted -= OnFileChanged;
            watcher.Renamed -= OnFileChanged;
            watcher.Error -= OnWatcherError;
            watcher.Dispose();
        }

        _watchers.Clear();
        _watchedWorkTreePaths.Clear();
        _activeRepositoryId = null;
        _activeRepositoryPath = null;
        _activeGitDirectory = null;
        _activeWorkTreeDirectory = null;
        _ignoreMatcher = null;
        _commitGraphSnapshot = null;
        _workTreeSnapshot = null;
        _pendingObservedChanges.Clear();
        _pendingObservedChangesOverflowed = false;
        _recentObservedChanges.Clear();
        _recentObservedChangesCleanupTimer.Change(
            Timeout.InfiniteTimeSpan,
            Timeout.InfiniteTimeSpan);
    }

}
