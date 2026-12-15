using ExpressThat.LovelyGit.Services.Git.Branches;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Operations;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Refs;

namespace ExpressThat.LovelyGit.Services.Git.Cli;

internal sealed partial class GitRepositoryOperationService
{
    internal delegate Task<GitOperationResult> RunGit(
        string name, IReadOnlyList<string> arguments, string directory, string hint, CancellationToken token);

    private readonly RunGit _runGit;

    public GitRepositoryOperationService(GitOperationService operations)
    {
        _runGit = operations.ExecuteBufferedAsync;
    }

    internal GitRepositoryOperationService(RunGit runGit) => _runGit = runGit;

    public Task<GitRepositoryOperationOutcome> MergeAsync(
        ResolveSavedCheckout resolve,
        string branchName,
        CancellationToken cancellationToken) =>
        IntegrateAsync(resolve, GitRepositoryOperationKind.Merge, branchName, cancellationToken);

    public Task<GitRepositoryOperationOutcome> RebaseAsync(
        ResolveSavedCheckout resolve,
        string branchName,
        CancellationToken cancellationToken) =>
        IntegrateAsync(resolve, GitRepositoryOperationKind.Rebase, branchName, cancellationToken);

    public Task<GitRepositoryOperationOutcome> CherryPickAsync(
        ResolveSavedCheckout resolve,
        string commitHash,
        CancellationToken cancellationToken) =>
        CherryPickAsync(resolve, [commitHash], cancellationToken);

    public Task<GitRepositoryOperationOutcome> CherryPickAsync(
        ResolveSavedCheckout resolve,
        IReadOnlyList<string> commitHashes,
        CancellationToken cancellationToken) =>
        StartAsync(
            resolve,
            GitRepositoryOperationKind.CherryPick,
            "Cherry-pick commits",
            BuildCommitOperationArguments("cherry-pick", commitHashes),
            "Resolve and stage cherry-pick conflicts, then continue or abort the cherry-pick.",
            cancellationToken);

    public Task<GitRepositoryOperationOutcome> RevertAsync(
        ResolveSavedCheckout resolve,
        string commitHash,
        CancellationToken cancellationToken) =>
        RevertAsync(resolve, [commitHash], cancellationToken);

    public Task<GitRepositoryOperationOutcome> RevertAsync(
        ResolveSavedCheckout resolve,
        IReadOnlyList<string> commitHashes,
        CancellationToken cancellationToken) =>
        StartAsync(
            resolve,
            GitRepositoryOperationKind.Revert,
            "Revert commits",
            BuildCommitOperationArguments("revert", commitHashes),
            "Resolve and stage revert conflicts, then continue or abort the revert.",
            cancellationToken);

    private async Task<GitRepositoryOperationOutcome> IntegrateAsync(
        ResolveSavedCheckout resolve, GitRepositoryOperationKind kind, string branchName, CancellationToken token)
    {
        if (!GitBranchNameValidator.IsValidBranchName(branchName))
            throw new ArgumentException("Branch name is not valid.", nameof(branchName));

        token.ThrowIfCancellationRequested();
        var paths = await resolve(token).ConfigureAwait(false);
        var name = branchName.Trim();
        var format = await GitRepositoryDiscovery.ReadObjectFormatAsync(paths.GitDirectory, token)
            .ConfigureAwait(false);
        var target = await GitHeadReader.ResolveRefAsync(paths.GitDirectory, "refs/heads/" + name, format, token)
            .ConfigureAwait(false) ?? throw new InvalidOperationException(
                $"Local branch '{name}' is unavailable. Refresh and choose a local branch again.");

        // A short name could resolve to a tag or remote. Pin the selected local tip
        // so even a ref change at process launch cannot substitute another commit.
        await resolve.RecheckAsync(paths, token).ConfigureAwait(false);
        RequireIdle(paths);
        var merge = kind == GitRepositoryOperationKind.Merge;
        return await ExecuteAsync(
            resolve, paths, kind,
            merge ? "Merge branch" : "Rebase branch",
            merge ? ["merge", "--no-edit", "--", target.Value] : ["rebase", "--", target.Value],
            merge
                ? "Resolve and stage merge conflicts, then continue or abort the merge."
                : "Resolve and stage rebase conflicts, then continue or abort the rebase.",
            token).ConfigureAwait(false);
    }

    private async Task<GitRepositoryOperationOutcome> StartAsync(
        ResolveSavedCheckout resolve,
        GitRepositoryOperationKind operation,
        string operationName,
        IReadOnlyList<string> arguments,
        string recoveryHint,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var paths = await resolve(cancellationToken).ConfigureAwait(false);
        RequireIdle(paths);
        return await ExecuteAsync(resolve, paths, operation, operationName, arguments, recoveryHint, cancellationToken)
            .ConfigureAwait(false);
    }

    private static void RequireIdle(GitRepositoryPaths paths)
    {
        if (GitRepositoryOperationStateReader.Read(paths.WorktreeGitDirectory) is { } activeOperation)
            throw new InvalidOperationException($"A {FormatOperationName(activeOperation)} is already in progress.");
    }

    private async Task<GitRepositoryOperationOutcome> ExecuteAsync(
        ResolveSavedCheckout resolve,
        GitRepositoryPaths paths,
        GitRepositoryOperationKind operation,
        string operationName,
        IReadOnlyList<string> arguments,
        string recoveryHint,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var result = await _runGit(operationName, arguments, paths.WorkTreeDirectory, recoveryHint, cancellationToken)
            .ConfigureAwait(false);
        await resolve.RecheckAfterGitAsync(paths).ConfigureAwait(false);
        if (result.IsSuccess)
            return new GitRepositoryOperationOutcome(IsCompleted: true, Operation: null, Message: null);

        var exception = new GitOperationException(result);
        var activeOperation = GitRepositoryOperationStateReader.Read(paths.WorktreeGitDirectory);
        if (activeOperation == operation)
            return new GitRepositoryOperationOutcome(false, activeOperation, exception.Message);

        throw exception;
    }

    private static string FormatOperationName(GitRepositoryOperationKind operation) =>
        operation == GitRepositoryOperationKind.CherryPick
            ? "cherry-pick"
            : operation.ToString().ToLowerInvariant();
}

internal sealed record GitRepositoryOperationOutcome(
    bool IsCompleted,
    GitRepositoryOperationKind? Operation,
    string? Message);
