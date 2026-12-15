using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Operations;
using ExpressThat.LovelyGit.Services.Git.Rebase;

namespace ExpressThat.LovelyGit.Services.Git.Cli;

internal sealed partial class GitRepositoryOperationService
{
    public async Task<GitRepositoryOperationOutcome> ContinueAsync(
        ResolveSavedCheckout resolve,
        GitRepositoryOperationKind kind,
        string? expectedOperationId,
        CancellationToken token)
    {
        var paths = await RequireReviewedAsync(resolve, kind, expectedOperationId, token).ConfigureAwait(false);
        var outcome = await ExecuteAsync(
            resolve, paths, kind,
            $"Continue {FormatOperationName(kind)}",
            ["-c", "core.editor=true", Subcommand(kind), "--continue"],
            "Resolve and stage every conflict before continuing.",
            token).ConfigureAwait(false);
        if (outcome.IsCompleted && kind == GitRepositoryOperationKind.Rebase)
            GitInteractiveRebaseService.Cleanup(paths.WorktreeGitDirectory);
        return outcome;
    }

    public async Task AbortAsync(
        ResolveSavedCheckout resolve,
        GitRepositoryOperationKind kind,
        string? expectedOperationId,
        CancellationToken token)
    {
        var paths = await RequireReviewedAsync(resolve, kind, expectedOperationId, token).ConfigureAwait(false);
        var result = await _runGit(
            $"Abort {FormatOperationName(kind)}",
            [Subcommand(kind), "--abort"],
            paths.WorkTreeDirectory,
            "Use the repository terminal to inspect and recover the operation state.",
            token).ConfigureAwait(false);
        await resolve.RecheckAfterGitAsync(paths).ConfigureAwait(false);
        if (!result.IsSuccess) throw new GitOperationException(result);
        if (kind == GitRepositoryOperationKind.Rebase)
            GitInteractiveRebaseService.Cleanup(paths.WorktreeGitDirectory);
    }

    private static async Task<GitRepositoryPaths> RequireReviewedAsync(
        ResolveSavedCheckout resolve, GitRepositoryOperationKind kind, string? expectedId, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var paths = await resolve(token).ConfigureAwait(false);
        await GitOperationReview.RequireCurrentAsync(paths, kind, expectedId, token).ConfigureAwait(false);
        await resolve.RecheckAsync(paths, token).ConfigureAwait(false);
        // Another client can start a different operation of the same kind while
        // the checkout is being verified. Check the markers at dispatch too.
        await GitOperationReview.RequireCurrentAsync(paths, kind, expectedId, token).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        return paths;
    }

    private static string Subcommand(GitRepositoryOperationKind operation) => operation switch
    {
        GitRepositoryOperationKind.CherryPick => "cherry-pick",
        GitRepositoryOperationKind.Revert => "revert",
        GitRepositoryOperationKind.Merge => "merge",
        GitRepositoryOperationKind.Rebase => "rebase",
        _ => throw new ArgumentOutOfRangeException(nameof(operation)),
    };

    public async Task<GitRepositoryOperationKind?> GetOperationAsync(
        string repositoryPath, CancellationToken cancellationToken)
    {
        var paths = await GitRepositoryDiscovery.ResolveRepositoryPathsAsync(repositoryPath, cancellationToken)
            .ConfigureAwait(false);
        return GitRepositoryOperationStateReader.Read(paths.WorktreeGitDirectory);
    }
}
