using CliWrap;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.WorkingTree.Models;

namespace ExpressThat.LovelyGit.Services.Git.WorkingTree;

internal sealed partial class WorkingTreeIndexService
{
    public static async Task<string> ReviewDiscardAsync(
        ResolveSavedCheckout resolve,
        IReadOnlyList<WorkingTreeChangedFile> files,
        CancellationToken cancellationToken)
    {
        var (paths, tracked, untracked) = await PrepareDiscardAsync(resolve, files, cancellationToken)
            .ConfigureAwait(false);
        var review = await WorkingTreeDiscardReview.CaptureAsync(paths, tracked, untracked, cancellationToken)
            .ConfigureAwait(false);
        await resolve.RecheckAsync(paths, cancellationToken).ConfigureAwait(false);
        return review.Full;
    }

    private static async Task<(GitRepositoryPaths Paths, List<string> Tracked, List<string> Untracked)> PrepareDiscardAsync(
        ResolveSavedCheckout resolve,
        IReadOnlyList<WorkingTreeChangedFile> files,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (files.Count == 0)
        {
            throw new InvalidOperationException("Select at least one file to discard.");
        }

        // Validate both groups before starting either destructive operation.
        var tracked = new List<string>();
        var untracked = new List<string>();
        var seen = new Dictionary<string, WorkingTreeChangeGroup>(StringComparer.Ordinal);
        foreach (var file in files)
        {
            if (file.Group is not (WorkingTreeChangeGroup.Unstaged or WorkingTreeChangeGroup.Untracked))
            {
                throw new InvalidOperationException("Only unstaged and untracked files can be discarded.");
            }

            var path = GitPathspecs.NormalizeFile(file.Path);
            if (!seen.TryAdd(path, file.Group))
            {
                if (seen[path] != file.Group)
                {
                    throw new InvalidOperationException("The file selection changed. Refresh before discarding.");
                }
                continue;
            }
            var group = file.Group == WorkingTreeChangeGroup.Unstaged ? tracked : untracked;
            group.Add(path);
        }

        var paths = await resolve(cancellationToken).ConfigureAwait(false);
        var root = paths.WorkTreeDirectory;
        ValidateDiscardFiles(root, tracked, allowDeleted: true, cancellationToken);
        ValidateDiscardFiles(root, untracked, allowDeleted: false, cancellationToken);

        return (paths, tracked, untracked);
    }

    public async Task DiscardChangesAsync(
        ResolveSavedCheckout resolve,
        IReadOnlyList<WorkingTreeChangedFile> files,
        CancellationToken cancellationToken,
        string? expectedReview = null)
    {
        var (paths, tracked, untracked) = await PrepareDiscardAsync(resolve, files, cancellationToken)
            .ConfigureAwait(false);
        if (string.IsNullOrEmpty(expectedReview))
        {
            throw new InvalidOperationException("Review the files before discarding changes.");
        }

        var current = await WorkingTreeDiscardReview.CaptureAsync(paths, tracked, untracked, cancellationToken)
            .ConfigureAwait(false);
        if (!string.Equals(expectedReview, current.Full, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "The selected files or repository changed since review. Refresh and review the changes again.");
        }

        await resolve.RecheckAsync(paths, cancellationToken).ConfigureAwait(false);
        var root = paths.WorkTreeDirectory;
        if (tracked.Count > 0)
        {
            await _gitCliService.CreateCommand(
                    ["--literal-pathspecs", "restore", "--worktree", "--pathspec-from-file=-", "--pathspec-file-nul"],
                    root)
                .WithStandardInputPipe(PipeSource.Create((stream, token) =>
                    GitPathspecs.WriteNullTerminatedAsync(stream, tracked, token)))
                .ExecuteAsync(cancellationToken)
                .ConfigureAwait(false);
        }

        if (untracked.Count == 0) return;

        try
        {
            if (tracked.Count > 0)
            {
                await resolve.RecheckAsync(paths, cancellationToken).ConfigureAwait(false);
                ValidateDiscardFiles(root, untracked, allowDeleted: false, cancellationToken);
                var remaining = await WorkingTreeDiscardReview.CaptureAsync(
                    paths, [], untracked, cancellationToken, afterRestore: true).ConfigureAwait(false);
                if (current.Untracked != remaining.Untracked)
                {
                    throw new InvalidOperationException("The untracked selection changed during restore.");
                }
                await resolve.RecheckAsync(paths, cancellationToken).ConfigureAwait(false);
            }

            await _gitCliService.CreateCommand(["--literal-pathspecs", "clean", "-f", "--", .. untracked], root)
                .ExecuteAsync(cancellationToken)
                .ConfigureAwait(false);
            if (untracked.Any(path => File.Exists(Path.Combine(root, path))))
            {
                throw new InvalidOperationException("Git left selected files in place. Refresh to check their status.");
            }
        }
        catch (Exception error) when (tracked.Count > 0 && error is not OperationCanceledException)
        {
            throw new InvalidOperationException(
                $"Tracked files were restored. Check the remaining untracked files before retrying. {error.Message}",
                error);
        }
    }

    private static void ValidateDiscardFiles(
        string root,
        List<string> paths,
        bool allowDeleted,
        CancellationToken cancellationToken)
    {
        foreach (var path in paths)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                // A literal directory path still selects its descendants in Git.
                if ((File.GetAttributes(Path.Combine(root, path)) & FileAttributes.Directory) == 0) continue;
            }
            catch (IOException error) when (error is FileNotFoundException or DirectoryNotFoundException)
            {
                if (allowDeleted) continue;
            }

            throw new InvalidOperationException(
                $"The selected file '{path}' is missing or is now a directory. Refresh before discarding.");
        }
    }
}
