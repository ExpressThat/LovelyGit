using ExpressThat.LovelyGit.Services.Git.CommitGraph.Models;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Refs;
using ExpressThat.LovelyGit.Services.Git.WorkingTree.Models;

namespace ExpressThat.LovelyGit.Services.Git.WorkingTree;

internal sealed partial class WorkingTreeChangeService
{
    private async Task<CommitFileDiffResponse> BuildStagedFileDiffAsync(
        string repositoryPath,
        string path,
        string? oldPath,
        CommitDiffViewMode viewMode,
        bool ignoreWhitespace,
        CancellationToken cancellationToken)
    {
        var paths = await GitRepositoryDiscovery.ResolveRepositoryPathsAsync(
            repositoryPath, cancellationToken).ConfigureAwait(false);
        var objectFormat = await GitRepositoryDiscovery.ReadObjectFormatAsync(
            paths.GitDirectory, cancellationToken).ConfigureAwait(false);
        var entries = await new GitIndexReader().ReadEntriesForPathAsync(
            paths.WorktreeGitDirectory, objectFormat, path, cancellationToken).ConfigureAwait(false);
        var indexEntry = entries.FirstOrDefault(entry => entry.Stage == 0);
        using var objectStore = new GitObjectStore(paths.GitDirectory, objectFormat);
        var headFile = await ReadHeadFileAsync(paths, objectFormat, objectStore, oldPath ?? path, cancellationToken)
            .ConfigureAwait(false);
        if (headFile == null && indexEntry == null)
            throw new FileNotFoundException($"File is absent from HEAD and the index: {path}", path);

        var oldBytes = headFile == null
            ? Array.Empty<byte>()
            : await ReadDiffBlobAsync(
                objectStore, headFile.ObjectId, headFile.Mode, cancellationToken).ConfigureAwait(false);
        var newBytes = indexEntry == null
            ? Array.Empty<byte>()
            : await ReadDiffBlobAsync(
                objectStore, indexEntry.ObjectId, indexEntry.Mode, cancellationToken).ConfigureAwait(false);
        var status = headFile != null
            && indexEntry != null
            && oldPath != null
            && !string.Equals(oldPath, path, StringComparison.Ordinal)
                ? "Renamed"
                : headFile == null
                    ? "Added"
                    : indexEntry == null
                        ? "Deleted"
                        : "Modified";
        return RenderWorkingDiff(
            paths.WorkTreeDirectory, WorkingTreeChangeGroup.Staged, path, status,
            viewMode, ignoreWhitespace, oldBytes, newBytes, cancellationToken);
    }

    internal static async Task<GitTreeFile?> ReadHeadFileAsync(
        GitRepositoryPaths paths,
        GitObjectFormat objectFormat,
        GitObjectStore objectStore,
        string path,
        CancellationToken cancellationToken)
    {
        var head = await GitHeadReader.ReadAsync(
            paths.WorktreeGitDirectory, paths.GitDirectory, objectFormat, cancellationToken)
            .ConfigureAwait(false);
        GitTreeFile? headFile = null;
        if (head.Target is { } headTarget)
        {
            var commitData = await objectStore.ReadObjectAsync(headTarget, cancellationToken)
                .ConfigureAwait(false);
            if (commitData.Kind != GitObjectKind.Commit)
            {
                throw new InvalidDataException($"Object is not a commit: {headTarget}");
            }

            var treeId = GitObjectParsers
                .ParseCommitTraversalHeader(headTarget, commitData.Data)
                .TreeHash;
            if (treeId is { } value)
            {
                headFile = await objectStore.TryGetTreeFileAsync(
                        value,
                        path,
                        cancellationToken)
                    .ConfigureAwait(false);
            }
        }

        return headFile;
    }
}
