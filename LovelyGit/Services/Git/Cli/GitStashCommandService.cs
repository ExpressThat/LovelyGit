using System.Collections.Concurrent;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Refs;
using CliWrap;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.Branches;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.WorkingTree;

namespace ExpressThat.LovelyGit.Services.Git.Stashes;

internal sealed partial class GitStashCommandService
{
    private readonly ConcurrentDictionary<string, byte> _mutating = new(StringComparer.OrdinalIgnoreCase);
    private readonly GitOperationService _gitOperationService;

    public GitStashCommandService(GitOperationService gitOperationService)
    {
        _gitOperationService = gitOperationService;
    }

    public Task ExecuteAsync(
        string repositoryPath,
        StashAction action,
        string? selector,
        string? message,
        bool includeUntracked,
        bool restoreIndex,
        bool selectedOnly,
        IReadOnlyList<string>? paths,
        CancellationToken cancellationToken,
        string? expectedCommitHash = null)
    {
        if (action != StashAction.Create && (selectedOnly || paths is { Count: > 0 }))
        {
            throw new InvalidOperationException("File paths are only valid when creating a stash.");
        }

        if (!selectedOnly && paths is { Count: > 0 })
        {
            throw new InvalidOperationException("Selected stash paths require selected-file scope.");
        }

        var selectedPaths = selectedOnly
            ? GitPathspecs.Normalize(paths ?? [])
            : [];
        var arguments = action switch
        {
            StashAction.Create => BuildCreateArguments(message, includeUntracked, selectedPaths.Count > 0),
            StashAction.Apply => BuildExistingArguments("apply", selector, restoreIndex, quiet: true),
            StashAction.Pop => BuildExistingArguments("pop", selector, restoreIndex, quiet: true),
            StashAction.Drop => BuildExistingArguments("drop", selector, restoreIndex: false, quiet: true),
            _ => throw new ArgumentOutOfRangeException(nameof(action), action, null),
        };

        return RunAsync(repositoryPath, action, arguments, selectedPaths, cancellationToken, expectedCommitHash);
    }

    public Task StashChangesAsync(
        string repositoryPath,
        string message,
        bool includeUntracked,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            throw new ArgumentException("Stash message is required.", nameof(message));
        }

        return ExecuteAsync(
            repositoryPath,
            StashAction.Create,
            selector: null,
            message,
            includeUntracked,
            restoreIndex: false,
            selectedOnly: false,
            paths: null,
            cancellationToken);
    }

    public Task ApplyStashAsync(
        string repositoryPath,
        string selector,
        CancellationToken cancellationToken,
        string expectedCommitHash) =>
        ExecuteAsync(repositoryPath, StashAction.Apply, NormalizeAlias(selector), null, false, false, false, null, cancellationToken, expectedCommitHash);

    public Task PopStashAsync(
        string repositoryPath,
        string selector,
        CancellationToken cancellationToken,
        string expectedCommitHash) =>
        ExecuteAsync(repositoryPath, StashAction.Pop, NormalizeAlias(selector), null, false, false, false, null, cancellationToken, expectedCommitHash);

    public Task DropStashAsync(
        string repositoryPath,
        string selector,
        CancellationToken cancellationToken,
        string expectedCommitHash) =>
        ExecuteAsync(repositoryPath, StashAction.Drop, NormalizeAlias(selector), null, false, false, false, null, cancellationToken, expectedCommitHash);

    public Task BranchFromStashAsync(
        string repositoryPath,
        string? selector,
        string? branchName,
        CancellationToken cancellationToken,
        string? expectedCommitHash = null)
    {
        var normalizedBranchName = branchName?.Trim() ?? string.Empty;
        if (!GitBranchNameValidator.IsValidBranchName(normalizedBranchName))
        {
            throw new ArgumentException("Branch name is not valid.", nameof(branchName));
        }

        var arguments = BuildExistingArguments(
            "branch",
            selector,
            restoreIndex: false,
            quiet: false).ToList();
        arguments.Insert(2, normalizedBranchName);
        return RunAsync(repositoryPath, StashAction.Branch, arguments, [], cancellationToken, expectedCommitHash);
    }

    private async Task RunAsync(
        string repositoryPath,
        StashAction action,
        IReadOnlyList<string> arguments,
        IReadOnlyList<string> selectedPaths,
        CancellationToken cancellationToken,
        string? expectedCommitHash)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var paths = await GitRepositoryDiscovery
            .ResolveRepositoryPathsAsync(repositoryPath, cancellationToken)
            .ConfigureAwait(false);
        if (!_mutating.TryAdd(paths.GitDirectory, 0))
            throw new InvalidOperationException("Another stash operation is running. Wait and try again.");
        try
        {
            if (action != StashAction.Create)
            {
                if (!GitObjectId.TryParse(expectedCommitHash, out var expected) ||
                    !TryGetStashIndex(arguments[^1], out var index) ||
                    !GitStashReview.Matches(paths.GitDirectory, index, expected, cancellationToken))
                    throw new StashSelectionChangedException();
                if (action == StashAction.Apply)
                {
                    // Apply accepts the immutable object ID. Pop, drop and branch need the reflog selector.
                    arguments = [.. arguments.SkipLast(1), expected.Value];
                }
            }
            await ExecuteGitAsync(paths, action, arguments, selectedPaths, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _mutating.TryRemove(paths.GitDirectory, out _);
        }
    }

    private async Task ExecuteGitAsync(
        GitRepositoryPaths paths,
        StashAction action,
        IReadOnlyList<string> arguments,
        IReadOnlyList<string> selectedPaths,
        CancellationToken cancellationToken)
    {
        var recoveryHint = action is StashAction.Apply or StashAction.Pop or StashAction.Branch
            ? "Resolve any conflicts in the working tree, then continue from there."
            : null;
        if (selectedPaths.Count == 0)
        {
            await _gitOperationService.ExecuteRequiredBufferedAsync(
                $"{action} stash",
                arguments,
                paths.WorkTreeDirectory,
                recoveryHint,
                cancellationToken).ConfigureAwait(false);
            return;
        }

        await _gitOperationService.ExecuteRequiredBufferedWithInputAsync(
            $"{action} stash",
            arguments,
            paths.WorkTreeDirectory,
            recoveryHint,
            PipeSource.Create((stream, token) =>
                GitPathspecs.WriteNullTerminatedAsync(stream, selectedPaths, token)),
            cancellationToken).ConfigureAwait(false);
    }
}

internal sealed class StashSelectionChangedException()
    : InvalidOperationException("The stash list changed. Review the latest entries and select the stash again.");
