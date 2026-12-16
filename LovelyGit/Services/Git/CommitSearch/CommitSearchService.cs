using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

namespace ExpressThat.LovelyGit.Services.Git.CommitSearch;

internal sealed partial class CommitSearchService : IDisposable
{
    private const int MaximumRetainedSessions = 3;
    private static readonly TimeSpan DefaultSessionRetention = TimeSpan.FromSeconds(30);
    private readonly object _gate = new();
    private readonly Dictionary<Guid, CancellationTokenSource> _activeSearches = new();
    private readonly Dictionary<Guid, RetainedSearchSession> _retainedSessions = new();
    private readonly Timer _expirationTimer;
    private readonly TimeSpan _sessionRetention;
    private bool _disposed;

    public CommitSearchService() : this(DefaultSessionRetention)
    {
    }

    internal CommitSearchService(TimeSpan sessionRetention)
    {
        _sessionRetention = sessionRetention > TimeSpan.Zero
            ? sessionRetention
            : throw new ArgumentOutOfRangeException(nameof(sessionRetention));
        _expirationTimer = new Timer(
            static state => ((CommitSearchService)state!).ExpireSessions(),
            this,
            Timeout.InfiniteTimeSpan,
            Timeout.InfiniteTimeSpan);
    }

    internal int RetainedSessionCount
    {
        get { lock (_gate) return _retainedSessions.Count; }
    }

    internal bool ExpirationScheduled { get; private set; }

    public Task<CommitSearchResponse> SearchAsync(
        Guid repositoryId, string repositoryPath, string query, string author, string scope,
        long? afterUnixSeconds, long? beforeUnixSeconds, int limit, bool deep) =>
        SearchAsync(repositoryId,
            token => new(GitRepositoryDiscovery.ResolveRepositoryPathsAsync(repositoryPath, token)),
            query, author, scope, afterUnixSeconds, beforeUnixSeconds, limit, deep);

    public async Task<CommitSearchResponse> SearchAsync(
        Guid repositoryId,
        ResolveSavedCheckout resolve,
        string query,
        string author,
        string scope,
        long? afterUnixSeconds,
        long? beforeUnixSeconds,
        int limit,
        bool deep)
    {
        CancellationTokenSource source;
        CancellationTokenSource? previous;
        NativeCommitSearchSession? session = null;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            source = new CancellationTokenSource();
            _activeSearches.Remove(repositoryId, out previous);
            _activeSearches[repositoryId] = source;
            if (_retainedSessions.Remove(repositoryId, out var retained))
            {
                session = retained.Session;
                ScheduleExpirationLocked();
            }
        }

        try
        {
            CancelIfActive(previous);
            // The caller owns the removed session. Never hold the service
            // lock during repository I/O or block cancellation in another tab.
            var paths = await resolve(source.Token).ConfigureAwait(false);
            source.Token.ThrowIfCancellationRequested();
            if (session != null && (!deep || !await session.MatchesAsync(
                paths, query, author, scope, afterUnixSeconds, beforeUnixSeconds, limit,
                source.Token).ConfigureAwait(false)))
            {
                session.Dispose();
                session = null;
            }
            source.Token.ThrowIfCancellationRequested();
            // The dialog initially displays 50 results, then requests 100.
            // Reserve room for their IDs from the first scan onward.
            var capacity = deep ? limit : NativeCommitSearchReader.MaximumResultLimit;
            session ??= await NativeCommitSearchSession.OpenAsync(
                paths, query, author, scope, afterUnixSeconds, beforeUnixSeconds, capacity, source.Token)
                .ConfigureAwait(false);
            var response = await session.ScanAsync(
                deep
                    ? NativeCommitSearchReader.DeepMaximumCommits
                    : NativeCommitSearchReader.DefaultMaximumCommits,
                deep
                    ? NativeCommitSearchReader.DeepMaximumDuration
                    : NativeCommitSearchReader.DefaultMaximumDuration,
                source.Token,
                deep ? null : NativeCommitSearchReader.DefaultResponsiveMatchScanCount,
                responseLimit: limit)
                .ConfigureAwait(false);
            // Restoring a pack need not change any refs. Retry incomplete roots
            // from scratch even when the reference fingerprint still matches.
            var retain = response.IsPartial && response.UnreadableTipCount == 0;
            if (retain) session.ReleaseIdleReaders();
            await resolve.RecheckAsync(paths, source.Token).ConfigureAwait(false);
            if (Complete(repositoryId, source, retain ? session : null))
            {
                session = null;
            }
            return response;
        }
        catch (Exception) when (source.IsCancellationRequested)
        {
            throw new OperationCanceledException(source.Token);
        }
        finally
        {
            session?.Dispose();
            lock (_gate)
            {
                if (_activeSearches.TryGetValue(repositoryId, out var current)
                    && ReferenceEquals(current, source))
                {
                    _activeSearches.Remove(repositoryId);
                }
            }

            source.Dispose();
        }
    }

    private static void CancelIfActive(CancellationTokenSource? source)
    {
        // A completed search can dispose its source after removal from the
        // active map and before a replacement or cancellation signals it.
        try { source?.Cancel(); }
        catch (ObjectDisposedException) { }
    }

    public void Cancel(Guid repositoryId)
    {
        CancellationTokenSource? activeSearch;
        NativeCommitSearchSession? retainedSession = null;
        lock (_gate)
        {
            if (_disposed) return;
            _activeSearches.Remove(repositoryId, out activeSearch);
            if (_retainedSessions.Remove(repositoryId, out var retained))
            {
                retainedSession = retained.Session;
            }
            ScheduleExpirationLocked();
        }

        CancelIfActive(activeSearch);
        retainedSession?.Dispose();
    }

    public void Dispose()
    {
        List<CancellationTokenSource> searches;
        List<NativeCommitSearchSession> sessions;
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            searches = _activeSearches.Values.ToList();
            _activeSearches.Clear();
            sessions = _retainedSessions.Values.Select(value => value.Session).ToList();
            _retainedSessions.Clear();
            ExpirationScheduled = false;
        }

        _expirationTimer.Dispose();
        foreach (var search in searches)
        {
            CancelIfActive(search);
        }
        foreach (var session in sessions)
        {
            session.Dispose();
        }
    }
}
