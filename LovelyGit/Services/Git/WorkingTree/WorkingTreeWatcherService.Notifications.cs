using ExpressThat.LovelyGit.Services.Git.WorkingTree.Models;
using ExpressThat.LovelyGit.Services.NativeMessaging;
using System.Diagnostics;

namespace ExpressThat.LovelyGit.Services.Git.WorkingTree;

internal sealed partial class WorkingTreeWatcherService : IDisposable
{
    private void QueueInvalidation(
        WorkingTreeChangedFile? observedChange = null, object? source = null, bool baselineChanged = false)
    {
        lock (_lock)
        {
            if (_disposed || _activeRepositoryId == null ||
                (source is FileSystemWatcher watcher && !_watchers.Contains(watcher)))
            {
                return;
            }

            if (baselineChanged)
            {
                // Files rewritten by checkout or staging are not evidence of local edits.
                // Leave the count to the authoritative refresh for this batch only.
                _recentObservedChanges.Clear();
                AddPendingObservedChange(null);
            }
            else if (observedChange != null)
            {
                if (ShouldSuppressObservedChange(observedChange)) return;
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

            ForgetParentCore();
            notification = new WorkingTreeChangedNotification
            {
                RepositoryId = _activeRepositoryId.Value,
                Generation = unchecked(++_generation),
                ObservedChanges = _omitObservedChanges
                    ? []
                    : [.. _pendingObservedChanges],
            };
            if (!_omitObservedChanges)
            {
                var timestamp = Stopwatch.GetTimestamp();
                foreach (var change in _pendingObservedChanges)
                {
                    RememberRecentObservedChange(change, timestamp);
                }
            }
            _pendingObservedChanges.Clear();
            _omitObservedChanges = false;
        }

        _nativeMessaging.Send(
            NativeMessageType.WorkingTreeChanged,
            notification,
            NativeMessagingJsonContext.Default.NativeMessageResponseWorkingTreeChangedNotification);
    }

    private void AddPendingObservedChange(WorkingTreeChangedFile? change)
    {
        _omitObservedChanges = AccumulatePendingObservedChange(
            _pendingObservedChanges,
            _omitObservedChanges,
            change);
    }

    internal static bool AccumulatePendingObservedChange(
        List<WorkingTreeChangedFile> pendingChanges,
        bool omit,
        WorkingTreeChangedFile? change)
    {
        if (omit) return true;
        if (change == null)
        {
            pendingChanges.Clear();
            return true;
        }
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

    private void StopActiveWatchers()
    {
        lock (_lock)
        {
            StopActiveWatchersCore();
        }
    }

    private void StopActiveWatchersCore()
    {
        ForgetParentCore();
        _location?.StopRecovery();
        _notificationsSuppressed = false;
        _workTreeDebounceTimer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        _graphDebounceTimer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        _lastGraphChange = null;
        _pendingGraphChanges = MetadataChange.None;
        _metadata = null;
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
        _ignoreRevision++;
        _ignoreMatcher = null;
        _headSnapshot = null;
        _workTreeSnapshot = null;
        _pendingObservedChanges.Clear();
        _omitObservedChanges = false;
        _recentObservedChanges.Clear();
        _recentObservedChangesCleanupTimer.Change(
            Timeout.InfiniteTimeSpan,
            Timeout.InfiniteTimeSpan);
    }

}
