using CliWrap;
using CliWrap.Buffered;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.WorkingTree.Models;

namespace ExpressThat.LovelyGit.Services.Git.WorkingTree;

internal sealed partial class WorkingTreeIndexService
{
    public Task StageHunkAsync(
        string repositoryPath,
        string path,
        string group,
        IReadOnlyList<WorkingTreePatchLine> lines,
        CancellationToken cancellationToken) =>
        ApplyHunkAsync(FromPath(repositoryPath), path, group, lines, reverse: false, cancellationToken);

    public Task UnstageHunkAsync(
        string repositoryPath,
        string path,
        IReadOnlyList<WorkingTreePatchLine> lines,
        CancellationToken cancellationToken) =>
        ApplyHunkAsync(FromPath(repositoryPath), path, group: null, lines, reverse: true, cancellationToken);

    private static ResolveSavedCheckout FromPath(string path) =>
        token => new ValueTask<GitRepositoryPaths>(GitRepositoryDiscovery.ResolveRepositoryPathsAsync(path, token));

    internal async Task ApplyHunkAsync(
        ResolveSavedCheckout resolve,
        string path,
        string? group,
        IReadOnlyList<WorkingTreePatchLine> lines,
        bool reverse,
        CancellationToken cancellationToken)
    {
        if (lines.Count == 0)
        {
            throw new InvalidOperationException("A hunk must contain at least one changed line.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        var normalizedPath = GitPathspecs.NormalizeFile(path);
        if (normalizedPath.AsSpan().IndexOfAny('\r', '\n', '\t') >= 0)
        {
            throw new InvalidOperationException("This filename cannot be represented safely in a partial patch.");
        }

        if (!reverse && group is not ("Unstaged" or "Untracked"))
            throw new InvalidOperationException("Choose an unstaged or untracked change.");
        var selected = new PartialStageSelection(lines);
        var repositoryPaths = await resolve(cancellationToken).ConfigureAwait(false);

        var untracked = !reverse && string.Equals(group, "Untracked", StringComparison.Ordinal);
        var patch = await PreparePatchAsync(repositoryPaths, normalizedPath, selected, reverse, untracked, cancellationToken)
            .ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if (untracked)
        {
            // Let Git decide exclusions, including global and nested rules.
            // Creating the file in the patch avoids a temporary intent-to-add
            // entry and a second index mutation if the operation fails.
            var ignored = await _gitCliService.ExecuteBufferedAsync(
                ["check-ignore", "--quiet", "--", "./" + normalizedPath],
                repositoryPaths.WorkTreeDirectory, validateExitCode: false, cancellationToken)
                .ConfigureAwait(false);
            if (ignored.ExitCode == 0)
                throw new InvalidOperationException("This file is now ignored. Refresh before staging.");
            if (ignored.ExitCode != 1)
                throw new InvalidOperationException(FirstNonEmptyLine(ignored.StandardError)
                    ?? "Git could not check whether this file is ignored.");
        }

        // Preparation can outlive the checkout. Check the saved identity again
        // before handing Git a patch, even for a single selected line.
        var verified = await resolve(cancellationToken).ConfigureAwait(false);
        if (verified != repositoryPaths) throw PartialStageSelection.Stale();
        var result = await _gitCliService
            .CreateCommand(["apply", "--cached", "--whitespace=nowarn", "-"],
                repositoryPaths.WorkTreeDirectory, validateExitCode: false)
            .WithStandardInputPipe(PipeSource.FromBytes(patch))
            .ExecuteBufferedAsync(cancellationToken)
            .ConfigureAwait(false);
        if (result.ExitCode != 0)
        {
            var detail = FirstNonEmptyLine(result.StandardError);
            throw new InvalidOperationException(
                $"Git could not apply the selection. Refresh the diff and try again. {detail}".TrimEnd());
        }
        await resolve.RecheckAfterGitAsync(repositoryPaths).ConfigureAwait(false);
    }
}
