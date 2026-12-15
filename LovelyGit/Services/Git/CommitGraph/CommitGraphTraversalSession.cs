using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

namespace ExpressThat.LovelyGit.Services.Git.CommitGraph;

internal readonly record struct CommitGraphCommitPriority(long Seconds, int SortOrder, string Hash)
{
    public static CommitGraphCommitPriority FromCommit(GitCommit commit, bool prioritize = false)
    {
        return new CommitGraphCommitPriority(
            CommitGraphCommitMapper.GetGraphUnixTimeSeconds(commit),
            prioritize ? 0 : 1,
            commit.Hash.Value);
    }
}

internal sealed class CommitGraphTraversalSession
{
    private readonly HashSet<GitObjectId> _seenHashes = new();
    private readonly HashSet<GitObjectId> _processedHashes = new();

    public CommitGraphTraversalSession(Guid repositoryId)
    {
        RepositoryId = repositoryId;
    }

    public Guid RepositoryId { get; }

    public int Offset { get; private set; }

    public List<GitObjectId?> ActiveLaneTargets { get; private set; } = new();
    public List<int> ActiveLaneColors { get; private set; } = new();

    public int MaxLaneCount { get; private set; }
    public int NextColorIndex { get; private set; }

    public IReadOnlySet<GitObjectId> ProcessedHashes => _processedHashes;

    internal PriorityQueue<FrontierCommit, CommitGraphCommitPriority> ActiveFrontier { get; } =
        new(PriorityComparer.Instance);

    internal PriorityQueue<FrontierCommit, CommitGraphCommitPriority> TipFrontier { get; } =
        new(PriorityComparer.Instance);

    private Dictionary<GitObjectId, int>? _pendingChildren;
    private Dictionary<GitObjectId, PendingFrontierCommit>? _deferred;

    public int PendingCount => ActiveFrontier.Count + TipFrontier.Count + (_deferred?.Count ?? 0);

    // Only competing candidates need ordering constraints. A linear walk needs no
    // extra storage and no extra reads. Do not retain display text for queued tips.
    public void TrackParents(CommitGraphParentSet parents)
    {
        for (var index = 0; index < parents.Count; index++)
        {
            var hash = parents[index];
            _pendingChildren ??= new();
            _pendingChildren[hash] = _pendingChildren.GetValueOrDefault(hash) + 1;
        }
    }

    public bool DeferIfParent(PendingFrontierCommit pending)
    {
        var hash = pending.Commit.Hash;
        if (_pendingChildren?.ContainsKey(hash) != true)
        {
            return false;
        }

        _deferred ??= new();
        _deferred.Add(hash, pending);
        return true;
    }

    public void ReleaseParents(CommitGraphParentSet parents)
    {
        if (_pendingChildren is not { Count: > 0 }) return;

        for (var index = 0; index < parents.Count; index++)
        {
            var hash = parents[index];
            if (!_pendingChildren.TryGetValue(hash, out var children)) continue;
            if (children > 1)
            {
                _pendingChildren[hash] = children - 1;
                continue;
            }

            _pendingChildren.Remove(hash);
            if (_deferred != null && _deferred.Remove(hash, out var pending))
            {
                CommitGraphManager.RequeueCommit(this, pending);
            }
        }
    }

    // A missing object between pages or a corrupt cycle can leave only blocked
    // parents. Resume by normal priority so the remaining history stays reachable.
    public void RestoreDeferred()
    {
        if (_deferred is not { Count: > 0 }) return;

        _pendingChildren?.Clear();
        foreach (var pending in _deferred.Values)
        {
            CommitGraphManager.RequeueCommit(this, pending);
        }
        _deferred.Clear();
    }

    internal string? UnavailableCommitHash { get; private set; }

    public void MarkUnavailable(GitObjectId hash)
    {
        UnavailableCommitHash ??= hash.Value;
        _seenHashes.Add(hash);
        // Omit edges to objects with no drawable row, even if another branch
        // refers to the same missing parent later in the traversal.
        _processedHashes.Add(hash);
        foreach (var lane in CommitGraphLaneLayout.FindAllLanesByTarget(ActiveLaneTargets, hash))
        {
            ActiveLaneTargets[lane] = null;
            ActiveLaneColors[lane] = -1;
        }
    }

    public bool MarkSeen(GitObjectId hash)
    {
        return _seenHashes.Add(hash);
    }

    public void MarkProcessed(GitObjectId hash)
    {
        _processedHashes.Add(hash);
    }

    public void EnqueueActiveFrontier(GitObjectId hash, CommitGraphCommitPriority priority)
    {
        ActiveFrontier.Enqueue(new FrontierCommit(hash), priority);
    }

    public void EnqueueTipFrontier(GitObjectId hash, CommitGraphCommitPriority priority)
    {
        TipFrontier.Enqueue(new FrontierCommit(hash), priority);
    }

    public int AllocateColor()
    {
        return NextColorIndex++;
    }

    public void SaveState(
        int offset,
        List<GitObjectId?> activeLaneTargets,
        List<int> activeLaneColors,
        int maxLaneCount)
    {
        Offset = offset;
        ActiveLaneTargets = activeLaneTargets;
        ActiveLaneColors = activeLaneColors;
        MaxLaneCount = maxLaneCount;
    }

    internal readonly record struct FrontierCommit(GitObjectId Hash);

    internal readonly record struct PendingFrontierCommit(
        bool IsTip,
        FrontierCommit Commit,
        CommitGraphCommitPriority Priority);

    internal sealed class PriorityComparer : IComparer<CommitGraphCommitPriority>
    {
        public static PriorityComparer Instance { get; } = new();

        public int Compare(CommitGraphCommitPriority x, CommitGraphCommitPriority y)
        {
            var timeCompare = y.Seconds.CompareTo(x.Seconds);
            if (timeCompare != 0)
            {
                return timeCompare;
            }

            var sortCompare = x.SortOrder.CompareTo(y.SortOrder);
            return sortCompare != 0 ? sortCompare : string.CompareOrdinal(x.Hash, y.Hash);
        }
    }
}
