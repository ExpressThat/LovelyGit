using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

namespace ExpressThat.LovelyGit.Services.Git.Cli;

internal delegate ValueTask<GitRepositoryPaths> ResolveSavedCheckout(CancellationToken cancellationToken);

internal static class SavedCheckoutVerification
{
    // The resolver verifies the saved filesystem identity. Also require the
    // same worktree and admin paths that were used to prepare this command.
    public static async ValueTask RecheckAsync(
        this ResolveSavedCheckout resolve,
        GitRepositoryPaths expected,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var current = await resolve(cancellationToken).ConfigureAwait(false);
        if (current != expected)
        {
            throw new InvalidOperationException("The checkout changed. Refresh and review the changes again.");
        }
    }
}
