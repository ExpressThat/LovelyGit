using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Refs;
using ExpressThat.LovelyGit.Services.Git.WorkingTree.Models;

namespace ExpressThat.LovelyGit.Services.Git.WorkingTree;

internal sealed partial class ConflictResolutionService
{
    private static async Task<(ConflictSourceMetadata Source, bool Cacheable)> CreateCurrentSourceAsync(
        GitRepositoryPaths paths,
        GitObjectFormat format,
        GitIndexEntry? currentEntry,
        CancellationToken token)
    {
        GitHeadState head;
        var cacheable = true;
        try
        {
            head = await GitHeadReader.ReadAsync(
                paths.WorktreeGitDirectory, paths.GitDirectory, format, token).ConfigureAwait(false);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            token.ThrowIfCancellationRequested();
            // HEAD can still name the current branch while packed-refs is busy.
            // If HEAD itself is unreadable this second read must still fail.
            head = new GitHeadState(GitHeadReader.ReadBranchName(paths.WorktreeGitDirectory, token), null);
            cacheable = false;
        }
        return (new ConflictSourceMetadata
        {
            Label = "Current",
            RefName = head.BranchName,
            ObjectId = head.Target?.ToString() ?? currentEntry?.ObjectId.ToString(),
        }, cacheable);
    }

    private static async Task<(ConflictSourceMetadata Source, bool Cacheable)> CreateIncomingSourceAsync(
        string gitDirectory,
        string worktreeGitDirectory,
        GitObjectFormat objectFormat,
        GitIndexEntry? incomingEntry,
        CancellationToken cancellationToken)
    {
        var target = await ReadOperationTargetAsync(
            worktreeGitDirectory,
            objectFormat,
            cancellationToken).ConfigureAwait(false);
        string? matchingRef = null;
        var cacheable = true;
        if (target.HasValue)
        {
            try
            {
                matchingRef = await GitRefTargetNameReader.FindBranchNameAsync(
                    gitDirectory, objectFormat, target.Value, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                cancellationToken.ThrowIfCancellationRequested();
                // A label is optional. Keep the exact incoming commit and retry
                // the name on the next read after a transient filesystem error.
                cacheable = false;
            }
        }
        return (new ConflictSourceMetadata
        {
            Label = "Incoming",
            RefName = matchingRef,
            ObjectId = target?.ToString() ?? incomingEntry?.ObjectId.ToString(),
        }, cacheable);
    }

    private static async Task<GitObjectId?> ReadOperationTargetAsync(
        string worktreeGitDirectory,
        GitObjectFormat objectFormat,
        CancellationToken cancellationToken)
    {
        foreach (var name in new[] { "MERGE_HEAD", "CHERRY_PICK_HEAD", "REVERT_HEAD", "REBASE_HEAD" })
        {
            var path = Path.Combine(worktreeGitDirectory, name);
            if (!File.Exists(path))
            {
                continue;
            }

            var text = await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false);
            var firstLine = text.AsSpan().Trim();
            var newline = firstLine.IndexOfAny('\r', '\n');
            if (newline >= 0)
            {
                firstLine = firstLine[..newline];
            }

            if (GitObjectId.TryParse(firstLine, objectFormat, out var target))
            {
                return target;
            }
        }

        return null;
    }
}
