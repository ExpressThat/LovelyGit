using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

namespace ExpressThat.LovelyGit.Services.Git.CommitGraph;

public sealed partial class CommitGraphManager
{
    private HashSet<GitObjectId>? _shallowRoots;

    private async Task<HashSet<GitObjectId>?> ReadShallowRootsAsync(CancellationToken cancellationToken)
    {
        var path = Path.Combine(_repository.GitDirectory, "shallow");
        if (!File.Exists(path)) return null;
        var roots = new HashSet<GitObjectId>();
        await PooledTextLineReader.ReadAsync(
            path,
            (roots, format: _repository.ObjectFormat),
            static (line, state) =>
            {
                if (!GitObjectId.TryParse(line, state.format, out var id))
                {
                    throw new InvalidDataException("Invalid commit ID in Git's shallow boundary file.");
                }
                state.roots.Add(id);
            },
            cancellationToken).ConfigureAwait(false);
        return roots;
    }

    private CommitGraphParentSet GetGraphParents(
        GitCommit commit,
        IReadOnlySet<GitObjectId>? processedParents = null)
    {
        return new CommitGraphParentSet(
            commit,
            IsStashRef(commit) && commit.ParentHashCount > 1,
            processedParents,
            ShallowBoundary: _shallowRoots?.Contains(commit.Hash) == true);
    }

    private static bool IsStashRef(GitCommit commit)
    {
        foreach (var reference in commit.Refs)
        {
            if (reference.Kind == GitRefKind.Stash)
            {
                return true;
            }
        }

        return false;
    }

    private async Task<GitCommit?> TryReadCommitAsync(
        CommitGraphTraversalSession session,
        GitObjectId hash,
        bool collectRows,
        CancellationToken cancellationToken)
    {
        try
        {
            return collectRows
                ? await _repository.GetGraphCommitAsync(hash, cancellationToken).ConfigureAwait(false)
                : await _repository.GetGraphCommitHeaderAsync(hash, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception error) when (LovelyGitRepository.IsCommitReadFailure(error, cancellationToken))
        {
            session.MarkUnavailable(hash);
            return null;
        }
    }

    public static CommitGraphCursorState DecodeCursorState(string? cursor)
    {
        return CommitGraphCursor.Decode(cursor);
    }

    public static string EncodeCursorState(CommitGraphCursorState cursor)
    {
        return CommitGraphCursor.Encode(cursor);
    }
}
