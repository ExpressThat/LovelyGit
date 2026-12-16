using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

namespace ExpressThat.LovelyGit.Services.Git.CommitSearch;

internal sealed partial class NativeCommitSearchSession
{
    private async Task<CommitSearchResponse> BuildResponseAsync(int limit, CancellationToken token)
    {
        // Materialize only the requested rows. Earlier matches remain eligible
        // if the user expands the result limit while continuing this search.
        var results = new List<CommitSearchResult>(Math.Min(limit, _newestMatches.Count));
        var candidates = _newestMatches.UnorderedItems.OrderByDescending(
            item => item.Priority, NativeCommitSearchReader.SearchResultPriorityComparer.Instance);
        foreach (var candidate in candidates.Take(limit))
        {
            token.ThrowIfCancellationRequested();
            var commit = await _repository.GetCommitAsync(candidate.Element, token).ConfigureAwait(false);
            results.Add(NativeCommitSearchReader.ToResult(commit, _query));
        }

        return new CommitSearchResponse
        {
            Query = _query,
            Author = _author,
            Scope = _scope,
            AfterUnixSeconds = _afterUnixSeconds,
            BeforeUnixSeconds = _beforeUnixSeconds,
            Results = results,
            ScannedCommitCount = _scannedCount,
            MatchingCommitCount = _matchingCount,
            UnreadableTipCount = UnreadableTipCount,
            IsPartial = HasPending,
        };
    }

    private CommitSearchResponse BuildDirectResponse() => new()
    {
        Query = _query,
        Author = _author,
        Scope = _scope,
        Results = [_directResult!],
        ScannedCommitCount = 1,
        MatchingCommitCount = 1,
        IsPartial = false,
    };

    private bool HasPending => _primaryHistory.Count > 0 || _otherHistory.Count > 0;

    public void Dispose()
    {
        if (_disposed) return;
        _repository.Dispose();
        _disposed = true;
    }

    private static StringComparison PathComparison =>
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    private static async Task<(IReadOnlyList<GitCommit> Commits, int Unreadable)> ReadStartingCommitsAsync(
        LovelyGitRepository repository,
        string scope,
        CancellationToken cancellationToken)
    {
        if (scope.Length == 0)
        {
            var unreadable = 0;
            var commits = await repository.GetStartingCommitsAsync(
                cancellationToken, includeTags: true, onUnreadable: id =>
                {
                    if (repository.IsExpectedCommit(id)) unreadable++;
                }).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            if (commits.Count == 0 && unreadable > 0)
            {
                throw new IOException("LovelyGit could not read the commit history. Check the repository and try again.");
            }
            return (commits, unreadable);
        }
        if (!repository.TryResolveRefTarget(scope, out var target))
        {
            throw new ArgumentException($"Git ref not found: {scope}", nameof(scope));
        }
        return ([await repository.GetGraphCommitAsync(target, cancellationToken).ConfigureAwait(false)], 0);
    }
}
