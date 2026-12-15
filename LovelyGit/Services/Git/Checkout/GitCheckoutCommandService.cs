using ExpressThat.LovelyGit.Services.Git.Branches;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.Tags;

namespace ExpressThat.LovelyGit.Services.Git.Checkout;

internal sealed class GitCheckoutCommandService
{
    private readonly GitOperationService _operations;

    public GitCheckoutCommandService(GitCliService gitCliService)
    {
        _operations = new GitOperationService(gitCliService);
    }

    public async Task CheckoutCommitDetachedAsync(
        ResolveSavedCheckout resolve,
        string commitHash,
        CancellationToken cancellationToken)
    {
        var hash = NormalizeCommitHash(commitHash);
        cancellationToken.ThrowIfCancellationRequested();
        var paths = await resolve(cancellationToken).ConfigureAwait(false);
        await GitCommitExistenceReader.EnsureExistsAsync(paths, hash, cancellationToken).ConfigureAwait(false);
        await resolve.RecheckAsync(paths, cancellationToken).ConfigureAwait(false);
        await SwitchAsync(
            paths,
            "Check out commit",
            ["switch", "--quiet", "--detach", hash],
            cancellationToken).ConfigureAwait(false);
    }

    public Task CheckoutBranchAsync(
        ResolveSavedCheckout resolve,
        string branchName,
        CancellationToken cancellationToken) =>
        RunAsync(
            resolve,
            "Check out branch",
            ["switch", "--quiet", "--no-guess", "--", NormalizeBranchName(branchName)],
            cancellationToken);

    public Task CheckoutTagAsync(
        ResolveSavedCheckout resolve,
        string tagName,
        CancellationToken cancellationToken) =>
        RunAsync(
            resolve,
            "Check out tag",
            ["switch", "--quiet", "--detach", "refs/tags/" + NormalizeTagName(tagName)],
            cancellationToken);

    public Task CheckoutRemoteBranchAsync(
        ResolveSavedCheckout resolve,
        string remoteBranchName,
        string localBranchName,
        CancellationToken cancellationToken) =>
        RunAsync(
            resolve,
            "Check out remote branch",
            [
                "switch",
                "--quiet",
                "--create",
                NormalizeBranchName(localBranchName),
                "--track",
                "refs/remotes/" + NormalizeRemoteBranchName(remoteBranchName),
            ],
            cancellationToken);

    private async Task RunAsync(
        ResolveSavedCheckout resolve,
        string operationName,
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var paths = await resolve(cancellationToken).ConfigureAwait(false);
        await SwitchAsync(paths, operationName, arguments, cancellationToken).ConfigureAwait(false);
    }

    private async Task SwitchAsync(
        GitRepositoryPaths paths,
        string operationName,
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        await _operations.ExecuteRequiredBufferedAsync(
            operationName,
            arguments,
            paths.WorkTreeDirectory,
            "Refresh the repository and check the target. If working changes would be overwritten, commit or stash them first.",
            cancellationToken).ConfigureAwait(false);
    }

    private static string NormalizeBranchName(string branchName)
    {
        var normalized = branchName.Trim();
        return GitBranchNameValidator.IsValidBranchName(normalized)
            ? normalized
            : throw new ArgumentException("Branch name is not valid.", nameof(branchName));
    }

    private static string NormalizeTagName(string tagName)
    {
        var normalized = tagName.Trim();
        return GitTagNameValidator.IsValidTagName(normalized)
            ? normalized
            : throw new ArgumentException("Tag name is not valid.", nameof(tagName));
    }

    private static string NormalizeCommitHash(string commitHash)
    {
        var normalized = commitHash.Trim();
        if ((normalized.Length is not 40 and not 64) ||
            normalized.Any(character => !Uri.IsHexDigit(character)))
        {
            throw new ArgumentException("Commit hash is not valid.", nameof(commitHash));
        }

        return normalized;
    }

    private static string NormalizeRemoteBranchName(string branchName)
    {
        var normalized = branchName.Trim();
        var separator = normalized.IndexOf('/');
        if (separator <= 0 || separator == normalized.Length - 1 ||
            !GitRemoteNameValidator.IsValidRemoteName(normalized[..separator]) ||
            !GitBranchNameValidator.IsValidBranchName(normalized[(separator + 1)..]))
        {
            throw new ArgumentException("Remote branch name is not valid.", nameof(branchName));
        }

        return normalized;
    }
}
