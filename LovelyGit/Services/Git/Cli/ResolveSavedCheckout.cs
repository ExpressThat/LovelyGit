using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

namespace ExpressThat.LovelyGit.Services.Git.Cli;

internal delegate ValueTask<GitRepositoryPaths> ResolveSavedCheckout(CancellationToken cancellationToken);

internal static class SavedCheckoutVerification
{
    public static async ValueTask RecheckAfterGitAsync(this ResolveSavedCheckout resolve, GitRepositoryPaths paths)
    {
        try
        {
            await resolve.RecheckAsync(paths, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception error)
        {
            throw new InvalidOperationException(
                "Git may have changed the original checkout. Reconnect it and check its state before retrying. " +
                error.Message, error);
        }
    }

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
