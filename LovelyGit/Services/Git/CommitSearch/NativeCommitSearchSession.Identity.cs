using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Refs;

namespace ExpressThat.LovelyGit.Services.Git.CommitSearch;

internal sealed partial class NativeCommitSearchSession
{
    public async Task<bool> MatchesAsync(
        string repositoryPath,
        string query,
        string author,
        string scope,
        long? afterUnixSeconds,
        long? beforeUnixSeconds,
        int limit,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_disposed || !string.Equals(_repositoryPath, Path.GetFullPath(repositoryPath), PathComparison)
            || _query != query.Trim() || _author != author.Trim() || _scope != scope.Trim()
            || _afterUnixSeconds != afterUnixSeconds || _beforeUnixSeconds != beforeUnixSeconds
            || _resultLimit != Math.Clamp(limit, 1, NativeCommitSearchReader.MaximumResultLimit))
            return false;

        try
        {
            // A removed or repointed checkout may leave its former Git directory intact.
            // Resolve the user's selection again before trusting the retained frontier.
            var paths = await GitRepositoryDiscovery.ResolveRepositoryPathsAsync(repositoryPath, cancellationToken)
                .ConfigureAwait(false);
            if (!paths.GitDirectory.Equals(_repository.GitDirectory, PathComparison)
                || !paths.WorktreeGitDirectory.Equals(_repository.WorktreeGitDirectory, PathComparison)
                || !Directory.Exists(Path.Combine(paths.GitDirectory, "objects")))
                return false;

            var format = await GitRepositoryDiscovery.ReadObjectFormatAsync(paths.GitDirectory, cancellationToken)
                .ConfigureAwait(false);
            return format == _repository.ObjectFormat &&
                _repository.RefFingerprint == await GitRefReader.CreateFingerprintAsync(
                    paths.GitDirectory, paths.WorktreeGitDirectory,
                    objectFormat: format, cancellationToken: cancellationToken).ConfigureAwait(false);
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException
                                      or ArgumentException or NotSupportedException)
        {
            return false;
        }
    }
}
