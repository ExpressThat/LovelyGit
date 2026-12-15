using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Refs;

namespace ExpressThat.LovelyGit.Services.Git.WorkingTree;

internal sealed partial class WorkingTreeStatusListService
{
    private static bool HasStagedChanges(
        GitIndexStatusScan scan,
        GitObjectId? headTreeId)
    {
        return headTreeId == null
            ? scan.RootTreeId != null
            : scan.RootTreeId != headTreeId;
    }

    private static async Task<GitObjectId?> ReadHeadTreeIdAsync(
        string worktreeGitDirectory,
        string commonGitDirectory,
        GitObjectFormat objectFormat,
        CancellationToken cancellationToken)
    {
        var headTarget = await GitHeadReader.ResolveAsync(
            worktreeGitDirectory, commonGitDirectory, objectFormat, cancellationToken)
            .ConfigureAwait(false);
        if (headTarget == null)
        {
            return null;
        }

        using var objectStore = new GitObjectStore(commonGitDirectory, objectFormat);
        var data = await objectStore.ReadObjectAsync(headTarget.Value, cancellationToken)
            .ConfigureAwait(false);
        return data.Kind == GitObjectKind.Commit
            ? GitObjectParsers.ParseCommit(headTarget.Value, data.Data).TreeHash
            : null;
    }
}
