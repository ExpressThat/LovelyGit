using CliWrap;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.WorkingTree.Models;

namespace ExpressThat.LovelyGit.Services.Git.WorkingTree;

internal sealed partial class WorkingTreeIndexService
{
    private readonly GitCliService _gitCliService;
    private readonly IGitMaintenanceScheduler? _maintenanceScheduler;

    public WorkingTreeIndexService(
        GitCliService gitCliService,
        IGitMaintenanceScheduler? maintenanceScheduler = null)
    {
        _gitCliService = gitCliService;
        _maintenanceScheduler = maintenanceScheduler;
    }

    public Task StageAsync(
        string repositoryPath, IReadOnlyList<string> paths, bool includeAll, CancellationToken cancellationToken) =>
        UpdateFilesAsync(FromPath(repositoryPath), paths, includeAll, reverse: false, cancellationToken);

    public Task UnstageAsync(
        string repositoryPath, IReadOnlyList<string> paths, bool includeAll, CancellationToken cancellationToken) =>
        UpdateFilesAsync(FromPath(repositoryPath), paths, includeAll, reverse: true, cancellationToken);

    internal async Task UpdateFilesAsync(
        ResolveSavedCheckout resolve, IReadOnlyList<string> paths, bool includeAll, bool reverse,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var selected = includeAll ? null : GitPathspecs.Normalize(paths);
        var repository = await resolve(cancellationToken).ConfigureAwait(false);
        if (selected != null)
        {
            var action = reverse ? IndexSelectionAction.Unstage : IndexSelectionAction.Stage;
            await IndexFileSelection.ValidateAsync(_gitCliService, resolve, repository, selected, action, cancellationToken)
                .ConfigureAwait(false);
        }

        if (reverse)
            await UnstageVerifiedAsync(repository, selected, cancellationToken).ConfigureAwait(false);
        else
            await StageVerifiedAsync(repository, selected, cancellationToken).ConfigureAwait(false);
        await resolve.RecheckAfterGitAsync(repository).ConfigureAwait(false);
    }

    internal async Task StageVerifiedAsync(
        GitRepositoryPaths repositoryPaths, IReadOnlyList<string>? normalizedPaths, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (normalizedPaths == null)
        {
            await _gitCliService
                .CreateCommand(["add", "-A"], repositoryPaths.WorkTreeDirectory)
                .ExecuteAsync(cancellationToken)
                .ConfigureAwait(false);
            return;
        }

        await _gitCliService
            .CreateCommand(
                ["--literal-pathspecs", "add", "-A", "--pathspec-from-file=-", "--pathspec-file-nul"],
                repositoryPaths.WorkTreeDirectory)
            .WithStandardInputPipe(PipeSource.Create((stream, token) =>
                GitPathspecs.WriteNullTerminatedAsync(stream, normalizedPaths, token)))
            .ExecuteAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task UnstageVerifiedAsync(
        GitRepositoryPaths repositoryPaths, IReadOnlyList<string>? normalizedPaths, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (normalizedPaths == null)
        {
            await _gitCliService
                .CreateCommand(["reset", "-q", "HEAD", "--", "."], repositoryPaths.WorkTreeDirectory)
                .ExecuteAsync(cancellationToken)
                .ConfigureAwait(false);
            return;
        }

        await _gitCliService
            .CreateCommand(
                ["--literal-pathspecs", "reset", "-q", "--pathspec-from-file=-", "--pathspec-file-nul", "HEAD"],
                repositoryPaths.WorkTreeDirectory)
            .WithStandardInputPipe(PipeSource.Create((stream, token) =>
                GitPathspecs.WriteNullTerminatedAsync(stream, normalizedPaths, token)))
            .ExecuteAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public Task StageLineAsync(
        string repositoryPath,
        string path,
        string group,
        string changeType,
        int? oldLineNumber,
        int? newLineNumber,
        string oldText,
        string newText,
        string? oldLineEnding,
        string? newLineEnding,
        CancellationToken cancellationToken)
    {
        return StageHunkAsync(repositoryPath, path, group,
            [new WorkingTreePatchLine
            {
                ChangeType = changeType,
                OldLineNumber = oldLineNumber,
                NewLineNumber = newLineNumber,
                OldText = oldText,
                NewText = newText,
                OldLineEnding = oldLineEnding,
                NewLineEnding = newLineEnding,
            }], cancellationToken);
    }

    public Task UnstageLineAsync(
        string repositoryPath,
        string path,
        string changeType,
        int? oldLineNumber,
        int? newLineNumber,
        string oldText,
        string newText,
        string? oldLineEnding,
        string? newLineEnding,
        CancellationToken cancellationToken)
    {
        return UnstageHunkAsync(repositoryPath, path,
            [new WorkingTreePatchLine
            {
                ChangeType = changeType,
                OldLineNumber = oldLineNumber,
                NewLineNumber = newLineNumber,
                OldText = oldText,
                NewText = newText,
                OldLineEnding = oldLineEnding,
                NewLineEnding = newLineEnding,
            }], cancellationToken);
    }
}
