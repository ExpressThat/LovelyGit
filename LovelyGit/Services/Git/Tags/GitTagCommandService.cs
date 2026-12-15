using ExpressThat.LovelyGit.Services.Git.Cli;

namespace ExpressThat.LovelyGit.Services.Git.Tags;

internal sealed class GitTagCommandService
{
    internal delegate Task RunGit(
        string operation, IReadOnlyList<string> arguments, string directory, string hint, CancellationToken token);

    private readonly RunGit _runGit;
    private readonly GitRemoteDestination.ReadConfig _readConfig;

    public GitTagCommandService(GitOperationService operations)
    {
        _runGit = operations.ExecuteRequiredBufferedAsync;
        _readConfig = operations.ReadTransferConfigAsync;
    }

    internal GitTagCommandService(RunGit runGit)
    {
        _runGit = runGit;
        _readConfig = new GitCliService().ReadTransferConfigAsync;
    }

    public async Task CreateTagAsync(
        ResolveSavedCheckout resolve,
        string tagName,
        string commitHash,
        bool isAnnotated,
        bool sign,
        string? message,
        CancellationToken cancellationToken)
    {
        var name = NormalizeTagName(tagName);
        var target = NormalizeCommitHash(commitHash);
        if (sign && !isAnnotated)
        {
            throw new ArgumentException("Signed tags must be annotated.", nameof(isAnnotated));
        }
        var normalizedMessage = isAnnotated ? NormalizeMessage(message) : null;
        cancellationToken.ThrowIfCancellationRequested();
        var paths = await resolve(cancellationToken).ConfigureAwait(false);
        await GitCommitExistenceReader.EnsureExistsAsync(paths, target, cancellationToken)
            .ConfigureAwait(false);

        IReadOnlyList<string> arguments = isAnnotated
            ? ["tag", sign ? "--sign" : "--annotate", "--message", normalizedMessage!, "--", name, target]
            : ["tag", "--", name, target];
        await resolve.RecheckAsync(paths, cancellationToken).ConfigureAwait(false);
        await _runGit(
            "Create tag",
            arguments,
            paths.WorkTreeDirectory,
            sign
                ? "Configure user.signingKey and gpg.format, then verify the target commit exists."
                : "Choose a unique valid tag name and verify the target commit exists.",
            cancellationToken).ConfigureAwait(false);
    }

    public Task DeleteTagAsync(
        ResolveSavedCheckout resolve,
        string tagName,
        CancellationToken cancellationToken) =>
        RunAsync(
            resolve,
            "Delete tag",
            ["tag", "--delete", "--", NormalizeTagName(tagName)],
            "Verify the local tag still exists.",
            cancellationToken);

    public Task PushTagAsync(
        ResolveSavedCheckout resolve,
        string remoteName,
        string tagName,
        CancellationToken cancellationToken)
    {
        var remote = NormalizeRemoteName(remoteName);
        var name = NormalizeTagName(tagName);
        return RunAsync(
            resolve,
            "Push tag",
            ["push", remote, $"refs/tags/{name}:refs/tags/{name}"],
            "Check authentication, remote permissions, and whether the remote tag already differs.",
            cancellationToken, remote);
    }

    public Task DeleteRemoteTagAsync(
        ResolveSavedCheckout resolve,
        string remoteName,
        string tagName,
        CancellationToken cancellationToken)
    {
        var remote = NormalizeRemoteName(remoteName);
        var name = NormalizeTagName(tagName);
        return RunAsync(
            resolve,
            "Delete remote tag",
            ["push", remote, "--delete", $"refs/tags/{name}"],
            "Check authentication, remote permissions, and whether the remote tag still exists.",
            cancellationToken, remote);
    }

    private async Task RunAsync(
        ResolveSavedCheckout resolve,
        string operationName,
        IReadOnlyList<string> arguments,
        string recoveryHint,
        CancellationToken cancellationToken,
        string? remote = null)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var paths = remote == null
            ? await resolve(cancellationToken).ConfigureAwait(false)
            : await GitRemoteDestination.ResolveAsync(
                resolve, remote, GitTransfer.Push, _readConfig, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        await _runGit(
            operationName,
            arguments,
            paths.WorkTreeDirectory,
            recoveryHint,
            cancellationToken).ConfigureAwait(false);
    }

    private static string NormalizeTagName(string tagName)
    {
        var normalized = tagName?.Trim() ?? string.Empty;
        return GitTagNameValidator.IsValidTagName(normalized)
            ? normalized
            : throw new ArgumentException("Tag name is not valid.", nameof(tagName));
    }

    private static string NormalizeCommitHash(string commitHash)
    {
        var normalized = commitHash?.Trim() ?? string.Empty;
        if ((normalized.Length is not 40 and not 64) ||
            normalized.Any(character => !Uri.IsHexDigit(character)))
        {
            throw new ArgumentException("Commit hash is not valid.", nameof(commitHash));
        }
        return normalized;
    }

    private static string NormalizeRemoteName(string remoteName) =>
        GitRemoteNameValidator.IsValidRemoteName(remoteName)
            ? remoteName.Trim()
            : throw new ArgumentException("Remote name is not valid.", nameof(remoteName));

    private static string NormalizeMessage(string? message) =>
        string.IsNullOrWhiteSpace(message)
            ? throw new ArgumentException("An annotated tag message is required.", nameof(message))
            : message.Trim();
}
