using ExpressThat.LovelyGit.Services.Git.Cli;

namespace ExpressThat.LovelyGit.Services.Git.Lfs;

internal sealed class GitLfsCommandService
{
    private const int MaximumPatternLength = 4_096;
    internal delegate Task<(int ExitCode, string StandardOutput, string StandardError)> RunGit(
        string directory, string[] arguments, CancellationToken token);
    private readonly RunGit _runGit;
    private readonly NativeGitLfsStateReader _stateReader;

    public GitLfsCommandService(
        GitCliService gitCliService,
        NativeGitLfsStateReader stateReader)
    {
        _runGit = async (directory, arguments, token) =>
        {
            var result = await gitCliService.ExecuteBufferedAsync(arguments, directory, false, token)
                .ConfigureAwait(false);
            return (result.ExitCode, result.StandardOutput, result.StandardError);
        };
        _stateReader = stateReader;
    }

    internal GitLfsCommandService(RunGit runGit, NativeGitLfsStateReader stateReader)
    {
        _runGit = runGit;
        _stateReader = stateReader;
    }

    public async Task<LfsRepositoryState> ExecuteAsync(
        ResolveSavedCheckout resolve,
        GitLfsAction action,
        string? pattern,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var arguments = BuildArguments(action, pattern);
        var paths = await resolve(cancellationToken).ConfigureAwait(false);
        var edit = action is GitLfsAction.Track or GitLfsAction.Untrack;
        if (edit) LfsAttributesReader.CheckAttributesFile(Path.Combine(paths.WorkTreeDirectory, ".gitattributes"));
        cancellationToken.ThrowIfCancellationRequested();
        var result = await _runGit(paths.WorkTreeDirectory, arguments, cancellationToken)
            .ConfigureAwait(false);
        await resolve.RecheckAfterGitAsync(paths).ConfigureAwait(false);
        if (result.ExitCode != 0)
        {
            var error = result.StandardError.Trim();
            if (string.IsNullOrEmpty(error)) error = result.StandardOutput.Trim();
            throw new InvalidOperationException(
                string.IsNullOrEmpty(error) ? "Git LFS could not complete the operation." : error);
        }

        // Once Git succeeds, cancellation cannot undo its effects. Finish verification.
        var lookup = edit ? new LfsAttributesReader.Lookup(pattern!.Trim()) : null;
        LfsRepositoryState state;
        try
        {
            state = await _stateReader.ReadAsync(paths, CancellationToken.None, lookup).ConfigureAwait(false);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException
            or ArgumentException or InvalidOperationException or NotSupportedException)
        {
            throw new InvalidOperationException(
                "Git LFS finished, but its state could not be read. Refresh before retrying. " + error.Message, error);
        }
        await resolve.RecheckAfterGitAsync(paths).ConfigureAwait(false);
        LfsMutationResultValidator.EnsureApplied(action, pattern, state, lookup?.Found);
        return state;
    }

    internal static string[] BuildArguments(GitLfsAction action, string? pattern)
    {
        return action switch
        {
            GitLfsAction.Install => ["lfs", "install", "--local"],
            GitLfsAction.Track => ["lfs", "track", "--", ValidatePattern(pattern)],
            GitLfsAction.Untrack => ["lfs", "untrack", "--", ValidatePattern(pattern)],
            GitLfsAction.Fetch => ["lfs", "fetch"],
            GitLfsAction.Pull => ["lfs", "pull"],
            GitLfsAction.Prune => ["lfs", "prune"],
            _ => throw new ArgumentOutOfRangeException(nameof(action)),
        };
    }

    private static string ValidatePattern(string? pattern)
    {
        if (string.IsNullOrWhiteSpace(pattern))
        {
            throw new ArgumentException("An LFS path pattern is required.", nameof(pattern));
        }

        if (pattern.Length > MaximumPatternLength || pattern.IndexOfAny(['\0', '\r', '\n']) >= 0)
        {
            throw new ArgumentException("The LFS path pattern is invalid.", nameof(pattern));
        }

        return pattern;
    }
}
