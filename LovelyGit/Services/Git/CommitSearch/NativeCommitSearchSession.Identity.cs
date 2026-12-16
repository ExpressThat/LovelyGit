using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Refs;

namespace ExpressThat.LovelyGit.Services.Git.CommitSearch;

internal sealed partial class NativeCommitSearchSession
{
    public async Task<bool> MatchesAsync(
        GitRepositoryPaths paths,
        string query,
        string author,
        string scope,
        long? afterUnixSeconds,
        long? beforeUnixSeconds,
        int limit,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_disposed || !paths.WorkTreeDirectory.Equals(_repository.WorkTreeDirectory, PathComparison)
            || _query != query.Trim() || _author != author.Trim() || _scope != scope.Trim()
            || _afterUnixSeconds != afterUnixSeconds || _beforeUnixSeconds != beforeUnixSeconds
            || _capacity < Math.Clamp(limit, 1, NativeCommitSearchReader.MaximumResultLimit))
            return false;

        try
        {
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
