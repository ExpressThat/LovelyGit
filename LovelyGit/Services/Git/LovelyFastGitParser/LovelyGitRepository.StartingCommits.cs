using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Refs;

namespace ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

internal sealed partial class LovelyGitRepository
{
    // A tag can legitimately point to a tree or a blob. A branch, HEAD
    // or stash pointing at an unreadable commit means history is missing.
    internal bool IsExpectedCommit(GitObjectId id) =>
        id == HeadTarget || (_refsByCommit.TryGetValue(id, out var refs)
            && refs.Any(reference => reference.Kind is GitRefKind.Head or GitRefKind.Remote or GitRefKind.Stash));

    public async Task<IReadOnlyList<GitCommit>> GetStartingCommitsAsync(
        CancellationToken cancellationToken,
        bool includeTags = false,
        Action<GitObjectId>? onUnreadable = null)
    {
        var orderedIds = GetOrderedStartingCommitIds(includeTags, cancellationToken);
        return await ResolveStartingCommitsAsync(orderedIds, cancellationToken, onUnreadable).ConfigureAwait(false);
    }

    private List<GitObjectId> GetOrderedStartingCommitIds(bool includeTags, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var seenIds = new HashSet<GitObjectId>();
        var orderedIds = new List<GitObjectId>();
        if (HeadTarget != null && seenIds.Add(HeadTarget.Value))
        {
            orderedIds.Add(HeadTarget.Value);
        }

        // Two stable passes keep stash tips ahead of branches without sorting
        // a copy of the full reference dictionary on every traversal.
        AddTips(stashes: true);
        AddTips(stashes: false);
        return orderedIds;

        void AddTips(bool stashes)
        {
            foreach (var reference in _refsByFullName.Values)
            {
                token.ThrowIfCancellationRequested();
                if ((reference.Kind == GitRefKind.Stash) != stashes ||
                    (!includeTags && reference.Kind == GitRefKind.Tag)) continue;
                if (seenIds.Add(reference.Target)) orderedIds.Add(reference.Target);
            }
        }
    }

    private async Task<IReadOnlyList<GitCommit>> ResolveStartingCommitsAsync(
        IReadOnlyList<GitObjectId> orderedIds,
        CancellationToken cancellationToken,
        Action<GitObjectId>? onUnreadable)
    {
        var commits = new GitCommit?[orderedIds.Count];
        await Parallel.ForEachAsync(
                Enumerable.Range(0, orderedIds.Count),
                cancellationToken,
                async (index, itemCancellationToken) =>
                {
                    itemCancellationToken.ThrowIfCancellationRequested();
                    try
                    {
                        commits[index] = await GetGraphCommitAsync(orderedIds[index], itemCancellationToken)
                            .ConfigureAwait(false);
                    }
                    catch (Exception error) when (IsCommitReadFailure(error, itemCancellationToken))
                    {
                    }
                })
            .ConfigureAwait(false);

        // Report failures serially, in ref order, after the parallel reads finish.
        var resolved = new List<GitCommit>(commits.Length);
        for (var index = 0; index < commits.Length; index++)
        {
            if (commits[index] is { } commit) resolved.Add(commit);
            else onUnreadable?.Invoke(orderedIds[index]);
        }
        return resolved;
    }

}
