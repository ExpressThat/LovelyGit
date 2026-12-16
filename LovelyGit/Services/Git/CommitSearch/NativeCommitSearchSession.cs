using System.Diagnostics;
using System.Text;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

namespace ExpressThat.LovelyGit.Services.Git.CommitSearch;

internal sealed partial class NativeCommitSearchSession : IDisposable
{
    private readonly LovelyGitRepository _repository;
    private readonly string _query;
    private readonly string _author;
    private readonly string _scope;
    private readonly long? _afterUnixSeconds;
    private readonly long? _beforeUnixSeconds;
    private readonly int _capacity;
    private readonly byte[] _queryUtf8;
    private readonly byte[] _authorUtf8;
    private readonly Stack<GitObjectId> _primaryHistory = [];
    private readonly Queue<GitObjectId> _otherHistory;
    private readonly NativeCommitSearchSeenSet _seen;
    private readonly PriorityQueue<GitObjectId, NativeCommitSearchReader.SearchResultPriority>
        _newestMatches = new(NativeCommitSearchReader.SearchResultPriorityComparer.Instance);
    private readonly CommitSearchResult? _directResult;
    private int _scannedCount;
    private int _matchingCount;
    private int UnreadableTipCount { get; init; }
    private bool _disposed;

    private NativeCommitSearchSession(
        LovelyGitRepository repository,
        string query,
        string author,
        string scope,
        long? afterUnixSeconds,
        long? beforeUnixSeconds,
        int capacity,
        CommitSearchResult? directResult,
        IReadOnlyList<GitCommit> startingCommits)
    {
        _repository = repository;
        _query = query;
        _author = author;
        _scope = scope;
        _afterUnixSeconds = afterUnixSeconds;
        _beforeUnixSeconds = beforeUnixSeconds;
        _capacity = capacity;
        _queryUtf8 = Encoding.UTF8.GetBytes(query);
        _authorUtf8 = Encoding.UTF8.GetBytes(author);
        _directResult = directResult;
        _seen = new NativeCommitSearchSeenSet(repository.ObjectFormat);
        _otherHistory = new Queue<GitObjectId>(startingCommits.Count);
        foreach (var commit in startingCommits)
        {
            if (!_seen.Add(commit.Hash)) continue;
            if (commit.Hash == repository.HeadTarget) _primaryHistory.Push(commit.Hash);
            else _otherHistory.Enqueue(commit.Hash);
        }
    }

    public static async Task<NativeCommitSearchSession> OpenAsync(
        string repositoryPath,
        string query,
        string author,
        string scope,
        long? afterUnixSeconds,
        long? beforeUnixSeconds,
        int limit,
        CancellationToken cancellationToken)
    {
        var paths = await GitRepositoryDiscovery.ResolveRepositoryPathsAsync(repositoryPath, cancellationToken)
            .ConfigureAwait(false);
        return await OpenAsync(paths, query, author, scope, afterUnixSeconds, beforeUnixSeconds, limit, cancellationToken)
            .ConfigureAwait(false);
    }

    internal static async Task<NativeCommitSearchSession> OpenAsync(
        GitRepositoryPaths paths,
        string query,
        string author,
        string scope,
        long? afterUnixSeconds,
        long? beforeUnixSeconds,
        int limit,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var normalizedQuery = query.Trim();
        var normalizedAuthor = author.Trim();
        var normalizedScope = scope.Trim();
        var repository = await LovelyGitRepository.OpenAsync(paths, cancellationToken)
            .ConfigureAwait(false);
        try
        {
            if (!Directory.Exists(Path.Combine(repository.GitDirectory, "objects")))
                throw new DirectoryNotFoundException("Git objects are unavailable. Check the repository folder.");
            if (repository.RefFingerprint.Head.Length == 0)
                throw new IOException("Git HEAD is missing or empty. Check the selected checkout.");

            var directResult = normalizedAuthor.Length == 0
                && normalizedScope.Length == 0
                && afterUnixSeconds == null
                && beforeUnixSeconds == null
                ? await NativeCommitSearchReader.TryResolveHashAsync(
                    repository, normalizedQuery, cancellationToken).ConfigureAwait(false)
                : null;
            IReadOnlyList<GitCommit> startingCommits = [];
            var unreadable = 0;
            if (directResult == null)
            {
                (startingCommits, unreadable) = await ReadStartingCommitsAsync(
                    repository, normalizedScope, cancellationToken).ConfigureAwait(false);
            }
            return new NativeCommitSearchSession(
                repository,
                normalizedQuery,
                normalizedAuthor,
                normalizedScope,
                afterUnixSeconds,
                beforeUnixSeconds,
                Math.Clamp(limit, 1, NativeCommitSearchReader.MaximumResultLimit),
                directResult,
                startingCommits)
            {
                UnreadableTipCount = unreadable,
            };
        }
        catch
        {
            repository.Dispose();
            throw;
        }
    }

    internal void ReleaseIdleReaders() => _repository.ReleaseIdleReaders();

    public async Task<CommitSearchResponse> ScanAsync(
        int maximumCommits,
        TimeSpan maximumDuration,
        CancellationToken cancellationToken,
        int? responsiveMatchScanCount = null,
        int? responseLimit = null)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        cancellationToken.ThrowIfCancellationRequested();
        if (_directResult != null) return BuildDirectResponse();
        var scanLimit = Math.Max(1, maximumCommits);
        var startedAt = Stopwatch.GetTimestamp();
        var scannedAtStart = _scannedCount;
        var matchesAtStart = _matchingCount;
        while (HasPending && _scannedCount < scanLimit)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (((_scannedCount - scannedAtStart) & 63) == 0
                && maximumDuration != Timeout.InfiniteTimeSpan
                && Stopwatch.GetElapsedTime(startedAt) >= maximumDuration)
            {
                break;
            }

            await ScanNextAsync(cancellationToken).ConfigureAwait(false);
            if (_matchingCount > matchesAtStart
                && responsiveMatchScanCount is > 0
                && _scannedCount - scannedAtStart >= responsiveMatchScanCount.Value)
            {
                break;
            }
        }

        var limit = Math.Clamp(responseLimit ?? _capacity, 1, _capacity);
        return await BuildResponseAsync(limit, cancellationToken).ConfigureAwait(false);
    }

    private async ValueTask ScanNextAsync(CancellationToken cancellationToken)
    {
        var followsHead = _primaryHistory.Count > 0;
        var hash = followsHead ? _primaryHistory.Peek() : _otherHistory.Peek();
        var header = await _repository.GetCommitSearchHeaderAsync(
            hash, _queryUtf8, _query, _authorUtf8, _author, cancellationToken).ConfigureAwait(false);
        // A failed or cancelled read must leave this commit available to retry.
        if (followsHead) _primaryHistory.Pop();
        else _otherHistory.Dequeue();
        _scannedCount++;
        var matches = (header.TextMatches
                || (_query.Length > 0
                    && hash.Value.Contains(_query, StringComparison.OrdinalIgnoreCase)))
            && header.AuthorMatches
            && (_afterUnixSeconds == null || header.AuthorUnixSeconds >= _afterUnixSeconds.Value)
            && (_beforeUnixSeconds == null || header.AuthorUnixSeconds < _beforeUnixSeconds.Value);
        if (matches) AddMatch(hash, header.AuthorUnixSeconds);
        AddParents(header, followsHead);
    }

    private void AddMatch(GitObjectId hash, long authorUnixSeconds)
    {
        _matchingCount++;
        var priority = new NativeCommitSearchReader.SearchResultPriority(
            authorUnixSeconds, hash.Value);
        if (_newestMatches.Count < _capacity) _newestMatches.Enqueue(hash, priority);
        else _newestMatches.EnqueueDequeue(hash, priority);
    }

    private void AddParents(GitCommitSearchHeader header, bool followsHead)
    {
        if (followsHead)
        {
            for (var index = header.ParentHashCount - 1; index >= 0; index--)
            {
                var parent = header.GetParentHash(index);
                if (_seen.Add(parent)) _primaryHistory.Push(parent);
            }
            return;
        }

        for (var index = 0; index < header.ParentHashCount; index++)
        {
            var parent = header.GetParentHash(index);
            if (_seen.Add(parent)) _otherHistory.Enqueue(parent);
        }
    }

}
