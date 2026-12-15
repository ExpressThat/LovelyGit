using System.Collections.Concurrent;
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

    public Task<GitRepositoryPaths> ExecuteAsync(
        ResolveSavedCheckout resolve,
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
            StashAction.Apply or StashAction.Pop => BuildExistingArguments("apply", selector, restoreIndex, quiet: true),
            StashAction.Drop => BuildExistingArguments("drop", selector, restoreIndex: false, quiet: true),
            _ => throw new ArgumentOutOfRangeException(nameof(action), action, null),
        };

        return RunAsync(resolve, action, arguments, selectedPaths, cancellationToken, expectedCommitHash);
    }

    public Task StashChangesAsync(
        ResolveSavedCheckout resolve,
        string message,
        bool includeUntracked,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            throw new ArgumentException("Stash message is required.", nameof(message));
        }

        return ExecuteAsync(
            resolve,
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
        ResolveSavedCheckout resolve,
        string selector,
        CancellationToken cancellationToken,
        string expectedCommitHash) =>
        ExecuteAsync(resolve, StashAction.Apply, NormalizeAlias(selector), null, false, false, false, null, cancellationToken, expectedCommitHash);

    public Task PopStashAsync(
        ResolveSavedCheckout resolve,
        string selector,
        CancellationToken cancellationToken,
        string expectedCommitHash) =>
        ExecuteAsync(resolve, StashAction.Pop, NormalizeAlias(selector), null, false, false, false, null, cancellationToken, expectedCommitHash);

    public Task DropStashAsync(
        ResolveSavedCheckout resolve,
        string selector,
        CancellationToken cancellationToken,
        string expectedCommitHash) =>
        ExecuteAsync(resolve, StashAction.Drop, NormalizeAlias(selector), null, false, false, false, null, cancellationToken, expectedCommitHash);

    public Task<GitRepositoryPaths> BranchFromStashAsync(
        ResolveSavedCheckout resolve,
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
        return RunAsync(resolve, StashAction.Branch, arguments, [], cancellationToken, expectedCommitHash);
    }

    private async Task<GitRepositoryPaths> RunAsync(
        ResolveSavedCheckout resolve,
        StashAction action,
        IReadOnlyList<string> arguments,
        IReadOnlyList<string> selectedPaths,
        CancellationToken cancellationToken,
        string? expectedCommitHash)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var paths = await resolve(cancellationToken).ConfigureAwait(false);
        if (!_mutating.TryAdd(paths.GitDirectory, 0))
            throw new InvalidOperationException("Another stash operation is running. Wait and try again.");
        try
        {
            if (action == StashAction.Create)
                await CreateAsync(resolve, paths, arguments, selectedPaths, cancellationToken).ConfigureAwait(false);
            else
                await RunReviewedAsync(resolve, paths, action, arguments, expectedCommitHash, cancellationToken)
                    .ConfigureAwait(false);
            return paths;
        }
        finally
        {
            _mutating.TryRemove(paths.GitDirectory, out _);
        }
    }

    private async Task CreateAsync(
        ResolveSavedCheckout resolve, GitRepositoryPaths paths, IReadOnlyList<string> arguments,
        IReadOnlyList<string> selectedPaths, CancellationToken token)
    {
        if (selectedPaths.Count > 0)
            await _gitOperationService.ValidateStashSelectionAsync(resolve, paths, selectedPaths, token)
                .ConfigureAwait(false);
        else
            await resolve.RecheckAsync(paths, token).ConfigureAwait(false);

        // Git exits zero for an empty selection. A successful save appends to the reflog,
        // even if an identical stash already has the same object ID.
        var log = Path.Combine(paths.GitDirectory, "logs", "refs", "stash");
        var before = new FileInfo(log);
        var length = before.Exists ? before.Length : 0;
        await ExecuteGitAsync(paths, StashAction.Create, arguments, selectedPaths, token).ConfigureAwait(false);
        await resolve.RecheckAfterGitAsync(paths).ConfigureAwait(false);
        var after = new FileInfo(log);
        if (!after.Exists || after.Length <= length)
            throw new InvalidOperationException(
                "Could not verify a new stash. Check the stash list, selected files and whether untracked files are included.");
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
