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

    public async Task StageAsync(
        string repositoryPath,
        IReadOnlyList<string> paths,
        bool includeAll,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var normalizedPaths = includeAll ? null : GitPathspecs.Normalize(paths);
        var repositoryPaths = await GitRepositoryDiscovery
            .ResolveRepositoryPathsAsync(repositoryPath, cancellationToken)
            .ConfigureAwait(false);
        await StageVerifiedAsync(repositoryPaths, normalizedPaths, cancellationToken).ConfigureAwait(false);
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

    public async Task UnstageAsync(
        string repositoryPath,
        IReadOnlyList<string> paths,
        bool includeAll,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var normalizedPaths = includeAll ? null : GitPathspecs.Normalize(paths);
        var repositoryPaths = await GitRepositoryDiscovery
            .ResolveRepositoryPathsAsync(repositoryPath, cancellationToken)
            .ConfigureAwait(false);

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
