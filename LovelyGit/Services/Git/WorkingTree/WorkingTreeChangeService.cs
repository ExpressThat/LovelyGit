using System.Security.Cryptography;
using ColorCode;
using ColorCode.Common;
using ColorCode.Compilation;
using ColorCode.Parsing;
using ExpressThat.LovelyGit.Services.Diagnostics;
using ExpressThat.LovelyGit.Services.Git.CommitGraph.Models;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Refs;
using ExpressThat.LovelyGit.Services.Git.WorkingTree.Models;

namespace ExpressThat.LovelyGit.Services.Git.WorkingTree;

internal sealed partial class WorkingTreeChangeService
{
    private const int MaxSyntaxHighlightedCharacters = 750_000;
    private const int MaxSyntaxHighlightedLineLength = 2_000;

    public async Task<WorkingTreeChangesResponse> GetChangesAsync(
        string repositoryPath,
        CancellationToken cancellationToken)
    {
        using var repository = await LovelyGitRepository.OpenAsync(repositoryPath, cancellationToken).ConfigureAwait(false);
        var indexSnapshot = await new GitIndexReader()
            .ReadSnapshotAsync(repository.GitDirectory, repository.ObjectFormat, cancellationToken)
            .ConfigureAwait(false);
        var indexEntries = indexSnapshot.Entries;
        var normalIndexEntries = indexEntries
            .Where(entry => entry.Stage == 0 && !entry.SkipWorkTree && !entry.IntentToAdd)
            .ToDictionary(entry => entry.Path, StringComparer.Ordinal);
        var unmerged = indexEntries
            .Where(entry => entry.Stage != 0)
            .GroupBy(entry => entry.Path, StringComparer.Ordinal)
            .Select(group => new WorkingTreeChangedFile
            {
                Path = group.Key,
                Status = "Unmerged",
                Group = WorkingTreeChangeGroup.Unmerged,
            })
            .OrderBy(file => file.Path, StringComparer.Ordinal)
            .ToList();

        var head = repository.HeadTarget == null
            ? null
            : await repository.GetCommitAsync(repository.HeadTarget.Value, cancellationToken).ConfigureAwait(false);
        var staged = head?.TreeHash != null && indexSnapshot.RootTreeId == head.TreeHash
            ? new List<WorkingTreeChangedFile>()
            : await BuildStagedChangesAsync(
                    repository,
                    head?.TreeHash == null
                        ? new Dictionary<string, GitTreeFile>(StringComparer.Ordinal)
                        : await ReadTreeFilesAsync(repository, head.TreeHash.Value, cancellationToken).ConfigureAwait(false),
                    normalIndexEntries,
                    cancellationToken)
                .ConfigureAwait(false);
        var unstaged = await BuildUnstagedChangesAsync(repository, normalIndexEntries, cancellationToken)
            .ConfigureAwait(false);
        var untracked = await BuildUntrackedChangesAsync(repository, normalIndexEntries.Keys, cancellationToken)
            .ConfigureAwait(false);

        return new WorkingTreeChangesResponse
        {
            Staged = staged,
            Unstaged = unstaged,
            Untracked = untracked,
            Unmerged = unmerged,
        };
    }

    public async Task<CommitFileDiffResponse> GetFileDiffAsync(
        string repositoryPath,
        string path,
        WorkingTreeChangeGroup group,
        CommitDiffViewMode viewMode,
        bool ignoreWhitespace,
        CancellationToken cancellationToken)
    {
        return await GetFileDiffAsync(
                repositoryPath,
                path,
                null,
                group,
                viewMode,
                ignoreWhitespace,
                cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<CommitFileDiffResponse> GetFileDiffAsync(
        string repositoryPath,
        string path,
        string? oldPath,
        WorkingTreeChangeGroup group,
        CommitDiffViewMode viewMode,
        bool ignoreWhitespace,
        CancellationToken cancellationToken)
    {
        using var trace = LovelyGitTrace.Time(
            "working-tree.file-diff",
            $"{group} {viewMode} {path}");
        path = WorkingTreePath.NormalizeRelative(path);
        oldPath = string.IsNullOrEmpty(oldPath) ? null : WorkingTreePath.NormalizeRelative(oldPath);
        if (group == WorkingTreeChangeGroup.Untracked)
        {
            var paths = await GitRepositoryDiscovery
                .ResolveRepositoryPathsAsync(repositoryPath, cancellationToken)
                .ConfigureAwait(false);
            return await BuildUntrackedFileDiffAsync(
                    paths.WorkTreeDirectory,
                    path,
                    viewMode,
                    ignoreWhitespace,
                    cancellationToken)
                .ConfigureAwait(false);
        }
        if (group == WorkingTreeChangeGroup.Unstaged)
        {
            return await BuildUnstagedFileDiffAsync(
                    repositoryPath, path, viewMode, ignoreWhitespace, cancellationToken)
                .ConfigureAwait(false);
        }
        if (group != WorkingTreeChangeGroup.Staged)
        {
            throw new InvalidOperationException("Unmerged file diffs are not available yet.");
        }

        return await BuildStagedFileDiffAsync(
                repositoryPath,
                path,
                oldPath,
                viewMode,
                ignoreWhitespace,
                cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task<CommitFileDiffResponse> BuildUnstagedFileDiffAsync(
        string repositoryPath,
        string path,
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
        var indexEntry = entries.FirstOrDefault(entry => entry.Stage == 0)
            ?? throw new FileNotFoundException("Index entry not found.", path);
        using var objectStore = new GitObjectStore(paths.GitDirectory, objectFormat);
        var oldBytes = await ReadDiffBlobAsync(
            objectStore, indexEntry.ObjectId, indexEntry.Mode, cancellationToken).ConfigureAwait(false);
        var worktreePath = WorkingTreePath.Resolve(paths.WorkTreeDirectory, path);
        var status = "Modified";
        byte[]? newBytes;
        try
        {
            newBytes = await ReadWorkingFileAsync(worktreePath, true, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException ||
            (error is UnauthorizedAccessException or IOException && Directory.Exists(worktreePath)))
        {
            status = "Deleted";
            newBytes = [];
        }
        if (newBytes == null)
        {
            return BuildBinaryFileDiff("WORKTREE", path, status, viewMode);
        }

        return RenderWorkingDiff(
            paths.WorkTreeDirectory,
            WorkingTreeChangeGroup.Unstaged,
            path,
            status,
            viewMode,
            ignoreWhitespace,
            oldBytes,
            newBytes,
            cancellationToken);
    }

    private async Task<CommitFileDiffResponse> BuildUntrackedFileDiffAsync(
        string workTreeDirectory,
        string path,
        CommitDiffViewMode viewMode,
        bool ignoreWhitespace,
        CancellationToken cancellationToken)
    {
        var worktreePath = WorkingTreePath.Resolve(workTreeDirectory, path);
        var untrackedBytes = await ReadWorkingFileAsync(worktreePath, true, cancellationToken)
            .ConfigureAwait(false);
        if (untrackedBytes == null)
        {
            return BuildBinaryFileDiff("WORKTREE", path, "Added", viewMode);
        }

        return RenderWorkingDiff(
            workTreeDirectory,
            WorkingTreeChangeGroup.Untracked,
            path,
            "Added",
            viewMode,
            ignoreWhitespace,
            Array.Empty<byte>(),
            untrackedBytes,
            cancellationToken);
    }

}
