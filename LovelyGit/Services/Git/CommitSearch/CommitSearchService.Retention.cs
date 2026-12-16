using System.Diagnostics;

namespace ExpressThat.LovelyGit.Services.Git.CommitSearch;

internal sealed partial class CommitSearchService
{
    private bool Complete(
        Guid repositoryId,
        CancellationTokenSource source,
        NativeCommitSearchSession? session)
    {
        NativeCommitSearchSession? evicted = null;
        lock (_gate)
        {
            if (_disposed
                || !_activeSearches.TryGetValue(repositoryId, out var current)
                || !ReferenceEquals(current, source))
            {
                throw new OperationCanceledException(source.Token);
            }
            _activeSearches.Remove(repositoryId);
            if (session == null) return false;

            if (_retainedSessions.Count >= MaximumRetainedSessions)
            {
                var oldest = _retainedSessions.MinBy(pair => pair.Value.RetainedAt);
                _retainedSessions.Remove(oldest.Key);
                evicted = oldest.Value.Session;
            }
            _retainedSessions[repositoryId] = new(session, Stopwatch.GetTimestamp());
            ScheduleExpirationLocked();
        }
        evicted?.Dispose();
        return true;
    }

    private void ExpireSessions()
    {
        List<NativeCommitSearchSession>? expired = null;
        lock (_gate)
        {
            if (_disposed) return;
            foreach (var (repositoryId, retained) in _retainedSessions)
            {
                if (Stopwatch.GetElapsedTime(retained.RetainedAt) < _sessionRetention) continue;
                _retainedSessions.Remove(repositoryId);
                (expired ??= []).Add(retained.Session);
            }

            ScheduleExpirationLocked();
        }

        if (expired is not null)
        {
            foreach (var session in expired) session.Dispose();
        }
    }

    private void ScheduleExpirationLocked()
    {
        if (_retainedSessions.Count == 0)
        {
            ExpirationScheduled = false;
            _expirationTimer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            return;
        }

        var oldest = _retainedSessions.MinBy(pair => pair.Value.RetainedAt).Value;
        var dueTime = _sessionRetention - Stopwatch.GetElapsedTime(oldest.RetainedAt);
        if (dueTime <= TimeSpan.Zero) dueTime = TimeSpan.FromMilliseconds(1);
        ExpirationScheduled = true;
        _expirationTimer.Change(dueTime, Timeout.InfiniteTimeSpan);
    }

    private sealed record RetainedSearchSession(
        NativeCommitSearchSession Session,
        long RetainedAt);
}
