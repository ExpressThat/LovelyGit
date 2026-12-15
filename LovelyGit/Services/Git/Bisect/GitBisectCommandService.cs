using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Operations;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Refs;

namespace ExpressThat.LovelyGit.Services.Git.Bisect;

internal sealed class GitBisectCommandService
{
    private readonly GitOperationService _operations;
    private readonly NativeGitBisectStateReader _reader;

    public GitBisectCommandService(
        GitOperationService operations,
        NativeGitBisectStateReader reader)
    {
        _operations = operations;
        _reader = reader;
    }

    public async Task<GitBisectState> ExecuteAsync(
        ResolveSavedCheckout resolve,
        GitBisectAction action,
        string? goodCommit,
        CancellationToken cancellationToken,
        string? expectedStateId = null)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var paths = await resolve(cancellationToken).ConfigureAwait(false);
        RequireNoOperation(paths);
        IReadOnlyList<string> arguments;
        if (action == GitBisectAction.Start)
        {
            arguments = await BuildStartArgumentsAsync(resolve, paths, goodCommit, cancellationToken)
                .ConfigureAwait(false);
        }
        else
        {
            await resolve.RecheckAsync(paths, cancellationToken).ConfigureAwait(false);
            var before = await _reader.ReadAsync(paths, cancellationToken).ConfigureAwait(false);
            arguments = BuildActiveArguments(action, before, expectedStateId);
            // The review may have streamed a large log on a removable drive.
            await resolve.RecheckAsync(paths, cancellationToken).ConfigureAwait(false);
        }
        RequireNoOperation(paths);
        cancellationToken.ThrowIfCancellationRequested();
        await _operations.ExecuteRequiredBufferedAsync(
                $"{action} bisect",
                arguments,
                paths.WorkTreeDirectory,
                "Reset the bisect session if you need to restore the starting branch.",
                cancellationToken)
            .ConfigureAwait(false);
        await resolve.RecheckAfterGitAsync(paths).ConfigureAwait(false);
        GitBisectState result;
        try
        {
            result = await _reader.ReadAsync(paths, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException
            or ArgumentException or InvalidOperationException or NotSupportedException)
        {
            throw new InvalidOperationException(
                "Git updated bisect, but the result could not be read. Reload the session before retrying.", error);
        }
        await resolve.RecheckAfterGitAsync(paths).ConfigureAwait(false);
        if (result.IsActive == (action == GitBisectAction.Reset))
            throw new InvalidOperationException(
                "The bisect session changed after Git ran. Reload it and check the checkout before retrying.");
        return result;
    }

    private static void RequireNoOperation(GitRepositoryPaths paths)
    {
        if (GitRepositoryOperationStateReader.Read(paths.WorktreeGitDirectory) is { } operation)
            throw new InvalidOperationException($"Finish or abort the current {operation} before changing bisect.");
    }

    private static async Task<IReadOnlyList<string>> BuildStartArgumentsAsync(
        ResolveSavedCheckout resolve,
        GitRepositoryPaths paths,
        string? goodCommit,
        CancellationToken cancellationToken)
    {
        RequireInactive(paths);
        var objectFormat = await GitRepositoryDiscovery
            .ReadObjectFormatAsync(paths.GitDirectory, cancellationToken)
            .ConfigureAwait(false);
        if (!GitObjectId.TryParse(goodCommit, objectFormat, out var goodId))
        {
            throw new ArgumentException("Select a valid known-good commit.", nameof(goodCommit));
        }
        var head = await GitHeadReader.ReadAsync(
            paths.WorktreeGitDirectory, paths.GitDirectory, objectFormat, cancellationToken).ConfigureAwait(false);
        if (head.Target is not { } badId)
            throw new InvalidOperationException("The repository does not have a HEAD commit.");
        if (badId == goodId)
            throw new InvalidOperationException("The known-good commit must be earlier than HEAD.");

        using var objectStore = new GitObjectStore(paths.GitDirectory, objectFormat);
        if (!await CommitExistsAsync(objectStore, goodId, cancellationToken).ConfigureAwait(false))
        {
            throw new ArgumentException("Select a valid known-good commit.", nameof(goodCommit));
        }

        await resolve.RecheckAsync(paths, cancellationToken).ConfigureAwait(false);
        var current = await GitHeadReader.ReadAsync(
            paths.WorktreeGitDirectory, paths.GitDirectory, objectFormat, cancellationToken).ConfigureAwait(false);
        if (current != head)
            throw new InvalidOperationException("HEAD changed. Review the starting branch and commit again.");
        RequireInactive(paths);
        return ["bisect", "start", badId.ToString(), goodId.ToString()];
    }

    private static async Task<bool> CommitExistsAsync(
        GitObjectStore objectStore,
        GitObjectId id,
        CancellationToken cancellationToken)
    {
        try
        {
            var data = await objectStore.ReadObjectWithoutCachingAsync(id, cancellationToken)
                .ConfigureAwait(false);
            return data.Kind == GitObjectKind.Commit;
        }
        catch (FileNotFoundException)
        {
            return false;
        }
    }

    private static void RequireInactive(GitRepositoryPaths paths)
    {
        if (Path.Exists(Path.Combine(paths.WorktreeGitDirectory, "BISECT_START")))
            throw new InvalidOperationException("A bisect session is already active.");
    }

    private static IReadOnlyList<string> BuildActiveArguments(
        GitBisectAction action, GitBisectState before, string? expectedStateId)
    {
        if (!before.IsActive)
            throw new InvalidOperationException("No bisect session is active.");
        if (string.IsNullOrEmpty(expectedStateId) || before.StateId != expectedStateId)
            throw new InvalidOperationException("The bisect session changed. Reload it and check the revision.");
        if (action == GitBisectAction.Reset) return ["bisect", "reset"];
        if (before.FirstBadCommit != null)
            throw new InvalidOperationException("Bisect has already found the first bad commit.");
        if (before.RevisionError != null || before.CurrentCommit == null)
            throw new InvalidOperationException(before.RevisionError ?? "The bisect revision is missing.");

        // Pin the reviewed candidate even if HEAD moves after validation.
        var verb = action switch
        {
            GitBisectAction.MarkGood => "good",
            GitBisectAction.MarkBad => "bad",
            GitBisectAction.Skip => "skip",
            _ => throw new ArgumentOutOfRangeException(nameof(action)),
        };
        return ["bisect", verb, before.CurrentCommit];
    }
}
