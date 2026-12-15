using System.Diagnostics;
using ExpressThat.LovelyGit.Services.Git.CommitGraph;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Worktrees;
using ExpressThat.LovelyGit.Services.Git.WorkingTree.Models;
using ExpressThat.LovelyGit.Services.NativeMessaging;

namespace ExpressThat.LovelyGit.Services.Git.WorkingTree;

internal sealed partial class WorkingTreeWatcherService
{
    // HEAD is small and often rewritten unchanged. Loose and packed refs are
    // event-driven so tab activation never has to enumerate or open them.
    private static ulong? ReadHeadSnapshot(string head)
    {
        try
        {
            using var file = new FileStream(head, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete, bufferSize: 1);
            var size = file.Length;
            if (size is 0 or > 4096) return null;
            Span<byte> bytes = stackalloc byte[(int)size];
            file.ReadExactly(bytes);
            var hash = FnvOffsetBasis;
            foreach (var value in bytes) AddByteToHash(ref hash, value);
            return hash;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // A failed read cannot prove that a notification was redundant.
            return null;
        }
    }

    private void QueueGraphInvalidation(object source, MetadataChange change)
    {
        lock (_lock)
        {
            if (_disposed || _metadata == null || _notificationsSuppressed ||
                source is not FileSystemWatcher watcher || !_watchers.Contains(watcher)) return;

            _refsChanged |= (change & MetadataChange.Refs) != 0;
            _worktreesChanged |= (change & MetadataChange.Worktrees) != 0;
            _lastGraphChange = Stopwatch.GetTimestamp();
            _graphDebounceTimer.Change(GraphDebounceDelay, Timeout.InfiniteTimeSpan);
        }
    }

    private void SendGraphInvalidation()
    {
        MetadataPaths metadata;
        long queuedAt;
        lock (_lock)
        {
            if (_disposed || _metadata == null || _lastGraphChange is not { } timestamp) return;
            var remaining = GraphDebounceDelay - Stopwatch.GetElapsedTime(timestamp);
            if (remaining > TimeSpan.Zero)
            {
                _graphDebounceTimer.Change(TimeSpan.FromMilliseconds(Math.Ceiling(remaining.TotalMilliseconds)),
                    Timeout.InfiniteTimeSpan);
                return;
            }
            metadata = _metadata;
            queuedAt = timestamp;
        }

        var head = ReadHeadSnapshot(metadata.Head);
        // Atomic HEAD replacement can emit a deletion just before the rename.
        var missing = head == null && !File.Exists(metadata.Head);
        bool onlyWorktrees;
        Guid repositoryId;
        int generation;
        lock (_lock)
        {
            // A newer write owns the next tick. A tab switch invalidates even a
            // callback already executing against the same checkout path.
            if (_disposed || _metadata != metadata || _lastGraphChange != queuedAt ||
                _activeRepositoryId is not { } id) return;
            _lastGraphChange = null;
            if (missing && _location != null)
            {
                QueueLocationChange(_location);
                return;
            }
            onlyWorktrees = !_refsChanged && head.HasValue && head == _headSnapshot;
            if (onlyWorktrees && !_worktreesChanged) return;
            _headSnapshot = head;
            _refsChanged = false;
            _worktreesChanged = false;
            repositoryId = id;
            generation = unchecked(++_graphGeneration);
        }

        if (onlyWorktrees)
        {
            _ = SendWorktreesAsync(metadata, repositoryId, generation);
            return;
        }

        try
        {
            _nativeMessaging.Send(
                NativeMessageType.CommitGraphChanged,
                new CommitGraphChangedNotification { RepositoryId = repositoryId, Generation = generation },
                NativeMessagingJsonContext.Default.NativeMessageResponseCommitGraphChangedNotification);
        }
        catch (Exception failure)
        {
            // A closing window must not turn a timer callback into an unhandled exception.
            Trace.TraceWarning("Could not notify the commit graph: {0}", failure);
        }
    }

    private async Task SendWorktreesAsync(MetadataPaths metadata, Guid id, int generation)
    {
        try
        {
            // The registry changed independently of refs. Avoid paging the
            // graph, reading the index, or enumerating unrelated branches.
            var rows = await GitWorktreeReader.ReadAsync(metadata.Paths, CancellationToken.None)
                .ConfigureAwait(false);
            lock (_lock)
            {
                if (_disposed || _notificationsSuppressed || _metadata != metadata ||
                    _graphGeneration != generation) return;
            }
            _nativeMessaging.Send(
                NativeMessageType.WorktreesChanged,
                new WorktreesChangedNotification
                {
                    RepositoryId = id,
                    Worktrees = RepositoryRefsService.VisibleWorktrees(rows),
                },
                NativeMessagingJsonContext.Default.NativeMessageResponseWorktreesChangedNotification);
        }
        catch (Exception failure)
        {
            Trace.TraceWarning("Could not refresh worktrees: {0}", failure);
        }
    }

    private void ThrowIfDisposed()
    {
        if (_disposed)
        {
            throw new ObjectDisposedException(nameof(WorkingTreeWatcherService));
        }
    }

    private static void AddStringToHash(ref ulong hash, string value)
    {
        foreach (var character in value.AsSpan())
        {
            AddByteToHash(ref hash, (byte)character);
            AddByteToHash(ref hash, (byte)(character >> 8));
        }
    }

    private static void AddByteToHash(ref ulong hash, byte value)
    {
        hash ^= value;
        hash *= FnvPrime;
    }

    private static void AddUInt64ToHash(ref ulong hash, ulong value)
    {
        for (var shift = 0; shift < 64; shift += 8)
        {
            AddByteToHash(ref hash, (byte)(value >> shift));
        }
    }
}
