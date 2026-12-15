using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Refs;

namespace ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

internal sealed partial class LovelyGitRepository
{
    public async Task<IReadOnlyList<GitCommit>> GetStartingCommitsAsync(
        CancellationToken cancellationToken,
        bool includeTags = false,
        Action<GitObjectId>? onUnreadable = null)
    {
        var orderedIds = GetOrderedStartingCommitIds(includeTags);
        return await ResolveStartingCommitsAsync(orderedIds, cancellationToken, onUnreadable).ConfigureAwait(false);
    }

    private List<GitObjectId> GetOrderedStartingCommitIds(bool includeTags)
    {
        var seenIds = new HashSet<GitObjectId>();
        var orderedIds = new List<GitObjectId>();
        if (HeadTarget != null && seenIds.Add(HeadTarget.Value))
        {
            orderedIds.Add(HeadTarget.Value);
        }

        foreach (var reference in _refsByFullName.Values
                     .Where(reference => includeTags || reference.Kind != GitRefKind.Tag)
                     .OrderBy(reference => reference.Kind == GitRefKind.Stash ? 0 : 1))
        {
            if (seenIds.Add(reference.Target))
            {
                orderedIds.Add(reference.Target);
            }
        }

        return orderedIds;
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
