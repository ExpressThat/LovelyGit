using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Refs;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.WorkingTree;

namespace ExpressThat.LovelyGit.Services.Git.Stashes;

internal sealed partial class GitStashCommandService
{
    private async Task RunReviewedAsync(
        ResolveSavedCheckout resolve, GitRepositoryPaths paths, StashAction action,
        IReadOnlyList<string> arguments, string? expectedCommitHash, CancellationToken token)
    {
        var selector = arguments[^1];
        await resolve.RecheckAsync(paths, token).ConfigureAwait(false);
        if (!GitObjectId.TryParse(expectedCommitHash, out var expected) ||
            !TryGetStashIndex(selector, out var index) ||
            !GitStashReview.Matches(paths.GitDirectory, index, expected, token))
            throw new StashSelectionChangedException();

        // Passing the object ID keeps apply pinned and prevents stash branch from
        // dropping a numbered entry on its own. Pop uses apply followed by a checked drop.
        if (action != StashAction.Drop)
            arguments = [.. arguments.SkipLast(1), expected.Value];

        await ExecuteGitAsync(paths, action, arguments, [], token).ConfigureAwait(false);
        if (action is not (StashAction.Pop or StashAction.Branch))
        {
            await resolve.RecheckAfterGitAsync(paths).ConfigureAwait(false);
            return;
        }

        try
        {
            await resolve.RecheckAsync(paths, token).ConfigureAwait(false);
            if (!GitStashReview.Matches(paths.GitDirectory, index, expected, token))
                throw new InvalidOperationException("The stash list changed.");

            var drop = BuildExistingArguments("drop", selector, restoreIndex: false, quiet: true);
            await ExecuteGitAsync(paths, StashAction.Drop, drop, [], token).ConfigureAwait(false);
            await resolve.RecheckAfterGitAsync(paths).ConfigureAwait(false);
        }
        catch (Exception error)
        {
            // The selection-changed response promises that no action was taken.
            // At this point the user must see that their work has been restored.
            var target = action == StashAction.Branch ? $" to branch '{arguments[2]}'" : "";
            throw new StashCleanupException(
                $"The stash was already applied{target}. Refresh the working tree and stash list before removing it. " +
                "Do not apply it again. " + error.Message, error);
        }
    }
}

internal sealed class StashCleanupException(string message, Exception cause)
    : InvalidOperationException(message, cause);
