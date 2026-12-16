using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Refs;

namespace ExpressThat.LovelyGit.Services.Git.Submodules;

internal sealed class NativeSubmoduleReader
{
    public async Task<List<GitSubmodule>> ReadAsync(
        string repositoryPath,
        CancellationToken cancellationToken)
    {
        var definitions = await GitModulesReader
            .ReadAsync(repositoryPath, cancellationToken)
            .ConfigureAwait(false);
        if (definitions.Count == 0) return [];

        using var repository = await LovelyGitRepository
            .OpenObjectDatabaseAsync(repositoryPath, cancellationToken)
            .ConfigureAwait(false);
        var headId = await repository.ResolveHeadAsync(cancellationToken).ConfigureAwait(false);
        GitCommit? head = headId.HasValue
            ? await repository.GetCommitAsync(headId.Value, cancellationToken)
                .ConfigureAwait(false)
            : null;
        var results = new List<GitSubmodule>(definitions.Count);
        foreach (var definition in definitions)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var submodulePath = ResolveSubmodulePath(repositoryPath, definition.Path);
            var gitlink = head?.TreeHash == null
                ? null
                : await repository
                    .TryGetTreeFileAsync(head.TreeHash.Value, definition.Path, cancellationToken)
                    .ConfigureAwait(false);
            var expected = gitlink?.Mode == "160000" ? gitlink.ObjectId.ToString() : null;
            var (current, review) = submodulePath == null
                ? (null, null)
                : await TryReadCurrentCommitAsync(submodulePath, definition, expected, cancellationToken)
                    .ConfigureAwait(false);
            results.Add(new GitSubmodule
            {
                Name = definition.Name,
                Path = definition.Path,
                Url = definition.Url,
                Branch = definition.Branch,
                ExpectedCommit = expected,
                CurrentCommit = current,
                ReviewId = review,
                State = GetState(expected, current),
            });
        }

        return results;
    }

    private static async Task<(string? Commit, string? Review)> TryReadCurrentCommitAsync(
        string path, GitSubmoduleDefinition definition, string? expected,
        CancellationToken cancellationToken)
    {
        if (!Directory.Exists(path) ||
            (!Directory.Exists(Path.Combine(path, ".git")) && !File.Exists(Path.Combine(path, ".git"))))
        {
            return default;
        }

        try
        {
            var paths = await GitRepositoryDiscovery
                .ResolveRepositoryPathsAsync(path, cancellationToken)
                .ConfigureAwait(false);
            var objectFormat = await GitRepositoryDiscovery
                .ReadObjectFormatAsync(paths.GitDirectory, cancellationToken)
                .ConfigureAwait(false);
            var head = await GitHeadReader.ReadAsync(
                paths.WorktreeGitDirectory, paths.GitDirectory, objectFormat, cancellationToken).ConfigureAwait(false);
            var current = head.Target?.Value;
            if (current == null || current != expected || paths.WorktreeGitDirectory != paths.GitDirectory ||
                DirectoryIdentity.Read(path) is not { } folder ||
                DirectoryIdentity.Read(paths.WorktreeGitDirectory) is not { } admin)
                return (current, null);
            return (current, SubmoduleReview.Create(definition, folder, admin, head));
        }
        catch (Exception exception) when (exception is
            InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            return default;
        }
    }

    private static string? ResolveSubmodulePath(string repositoryPath, string relativePath)
    {
        try
        {
            var folder = SubmoduleSelection.ResolveFolder(
                repositoryPath, SubmoduleSelection.Normalize(relativePath));
            SubmoduleSelection.RejectLink(Path.Combine(folder, ".git"));
            return folder;
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException
            or NotSupportedException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static SubmoduleState GetState(string? expected, string? current)
    {
        if (expected == null) return SubmoduleState.MissingFromHead;
        if (current == null) return SubmoduleState.Uninitialized;
        return string.Equals(expected, current, StringComparison.Ordinal)
            ? SubmoduleState.Current
            : SubmoduleState.DifferentCommit;
    }
}
