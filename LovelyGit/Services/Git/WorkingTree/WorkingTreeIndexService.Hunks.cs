using System.Text;
using CliWrap;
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
        ApplyHunkAsync(repositoryPath, path, group, lines, reverse: false, cancellationToken);

    public Task UnstageHunkAsync(
        string repositoryPath,
        string path,
        IReadOnlyList<WorkingTreePatchLine> lines,
        CancellationToken cancellationToken) =>
        ApplyHunkAsync(repositoryPath, path, group: null, lines, reverse: true, cancellationToken);

    private async Task ApplyHunkAsync(
        string repositoryPath,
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

        var patch = BuildHunkPatch(normalizedPath, lines);
        var repositoryPaths = await GitRepositoryDiscovery
            .ResolveRepositoryPathsAsync(repositoryPath, cancellationToken)
            .ConfigureAwait(false);

        var addedIntent = !reverse && string.Equals(group, "Untracked", StringComparison.Ordinal);
        var arguments = new List<string>
        {
            "apply",
            "--cached",
        };
        if (reverse)
        {
            arguments.Add("--reverse");
        }

        arguments.Add("--unidiff-zero");
        arguments.Add("--whitespace=nowarn");
        arguments.Add("-");
        if (addedIntent)
        {
            await AddIntentAsync(repositoryPaths, normalizedPath, cancellationToken).ConfigureAwait(false);
        }

        try
        {
            await _gitCliService
                .CreateCommand(arguments, repositoryPaths.WorkTreeDirectory)
                .WithStandardInputPipe(PipeSource.FromString(patch, Encoding.UTF8))
                .ExecuteAsync(cancellationToken)
                .ConfigureAwait(false);
        }
        catch
        {
            if (addedIntent)
            {
                await RemoveIntentAsync(repositoryPaths, normalizedPath).ConfigureAwait(false);
            }

            throw;
        }
    }

    private async Task AddIntentAsync(GitRepositoryPaths paths, string path, CancellationToken cancellationToken)
    {
        if (!File.Exists(Path.Combine(paths.WorkTreeDirectory, path)) ||
            (await ReadEntriesAsync(paths, path, cancellationToken).ConfigureAwait(false)).Count != 0)
        {
            throw new InvalidOperationException("This file is no longer untracked. Refresh before staging.");
        }

        await _gitCliService
            .CreateCommand(["--literal-pathspecs", "add", "-N", "--", path], paths.WorkTreeDirectory)
            .ExecuteAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task RemoveIntentAsync(GitRepositoryPaths paths, string path)
    {
        // Another application could have staged real content while the patch ran.
        var entries = await ReadEntriesAsync(paths, path, CancellationToken.None).ConfigureAwait(false);
        if (entries is not [{ IntentToAdd: true, Stage: 0 }]) return;

        await _gitCliService
            .CreateCommand(["--literal-pathspecs", "rm", "--cached", "--", path], paths.WorkTreeDirectory)
            .ExecuteAsync(CancellationToken.None)
            .ConfigureAwait(false);
    }

    private static async Task<IReadOnlyList<GitIndexEntry>> ReadEntriesAsync(
        GitRepositoryPaths paths, string path, CancellationToken cancellationToken)
    {
        var format = await GitRepositoryDiscovery.ReadObjectFormatAsync(paths.GitDirectory, cancellationToken)
            .ConfigureAwait(false);
        return await new GitIndexReader()
            .ReadEntriesForPathAsync(paths.WorktreeGitDirectory, format, path, cancellationToken)
            .ConfigureAwait(false);
    }
}
