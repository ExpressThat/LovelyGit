using ExpressThat.LovelyGit.Services.Data.Repositorys;
using ExpressThat.LovelyGit.Services.Git.CommitGraph.Models;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

namespace ExpressThat.LovelyGit.Services.Git.CommitGraph;

internal sealed partial class CommitDetailsService
{
    private readonly Func<Guid, string, CancellationToken, Task<CommitDetailsResponse?>> _getCachedDetailsAsync;
    private readonly Func<Guid, string, CommitDetailsResponse, CancellationToken, Task> _saveDetailsAsync;

    public CommitDetailsService(CommitGraphRepository commitGraphRepository)
    {
        _getCachedDetailsAsync = (repositoryId, hash, cancellationToken) =>
            commitGraphRepository.GetCommitDetailsAsync(repositoryId, hash, cancellationToken);
        _saveDetailsAsync = (repositoryId, hash, details, cancellationToken) =>
            commitGraphRepository.SaveCommitDetailsAsync(
                repositoryId,
                hash,
                details,
                cancellationToken);
    }

    internal CommitDetailsService(
        Func<Guid, string, CancellationToken, Task<CommitDetailsResponse?>> getCachedDetailsAsync,
        Func<Guid, string, CommitDetailsResponse, CancellationToken, Task> saveDetailsAsync,
        bool _)
    {
        _getCachedDetailsAsync = getCachedDetailsAsync;
        _saveDetailsAsync = saveDetailsAsync;
    }

    public Task<CommitDetailsResponse> GetCommitDetailsAsync(
        Guid repositoryId, string repositoryPath, GitObjectId commitId, CancellationToken cancellationToken) =>
        GetCommitDetailsCoreAsync(repositoryId, new CommitDetailsSource(repositoryPath), commitId,
            0, waitForPersistence: true, cancellationToken);

    public Task<CommitDetailsResponse> GetCommitDetailsAsync(
        Guid repositoryId, string repositoryPath, GitObjectId commitId, int parentIndex, CancellationToken cancellationToken) =>
        GetCommitDetailsAsync(repositoryId, new CommitDetailsSource(repositoryPath), commitId, parentIndex, cancellationToken);

    internal Task<CommitDetailsResponse> GetCommitDetailsAsync(
        Guid repositoryId, CommitDetailsSource source, GitObjectId commitId, int parentIndex, CancellationToken token) =>
        GetCommitDetailsCoreAsync(repositoryId, source, commitId, parentIndex, waitForPersistence: false, token);

    private async Task<CommitDetailsResponse> GetCommitDetailsCoreAsync(
        Guid repositoryId,
        CommitDetailsSource source,
        GitObjectId commitId,
        int parentIndex,
        bool waitForPersistence,
        CancellationToken token)
    {
        if (parentIndex < 0) throw new ArgumentOutOfRangeException(nameof(parentIndex));
        token.ThrowIfCancellationRequested();
        if (parentIndex > 0)
        {
            var comparison = await BuildAsync(source, commitId, parentIndex, token).ConfigureAwait(false);
            await source.VerifyAsync(token).ConfigureAwait(false);
            return comparison;
        }

        var key = new DetailsKey(repositoryId, commitId.Value);
        while (JoinRead(key) is { } waiting)
        {
            var shared = await waiting.WaitAsync(token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            if (shared == null) continue;
            await source.VerifyAsync(token).ConfigureAwait(false);
            return shared;
        }

        CommitDetailsResponse? result = null;
        try
        {
            var cached = GetPendingDetails(key);
            if (cached == null)
            {
                try
                {
                    cached = await _getCachedDetailsAsync(repositoryId, key.Hash, token).ConfigureAwait(false);
                }
                catch when (!token.IsCancellationRequested)
                {
                    // A failed cache read can be rebuilt from Git objects.
                }
            }

            await source.VerifyAsync(token).ConfigureAwait(false);
            if (cached?.Hash == key.Hash)
            {
                result = cached;
            }
            else
            {
                var details = await BuildAsync(source, commitId, 0, token).ConfigureAwait(false);
                await source.VerifyAsync(token).ConfigureAwait(false);
                if (!details.HasUnavailableObjects)
                {
                    await PersistOrQueueAsync(repositoryId, key.Hash, details, waitForPersistence, token)
                        .ConfigureAwait(false);
                }
                token.ThrowIfCancellationRequested();
                result = details;
            }
            return result;
        }
        finally
        {
            FinishRead(key, result);
        }
    }

    private static async Task<CommitDetailsResponse> BuildAsync(
        CommitDetailsSource source, GitObjectId commitId, int parentIndex, CancellationToken token)
    {
        using var repository = await source.OpenObjectsAsync(token).ConfigureAwait(false);
        var commit = await repository.GetCommitAsync(commitId, token).ConfigureAwait(false);
        var parent = await GetParentAsync(repository, commit, parentIndex, token).ConfigureAwait(false);
        return await new CommitDetailsBuilder(repository)
            .BuildAsync(commit, parent, token).ConfigureAwait(false);
    }

    private static async Task<GitCommit?> GetParentAsync(
        LovelyGitRepository repository,
        GitCommit commit,
        int parentIndex,
        CancellationToken cancellationToken)
    {
        if (commit.ParentHashCount == 0)
        {
            if (parentIndex == 0) return null;
            throw new ArgumentOutOfRangeException(nameof(parentIndex), "Commit parent does not exist.");
        }

        if (parentIndex >= commit.ParentHashCount)
        {
            throw new ArgumentOutOfRangeException(nameof(parentIndex), "Commit parent does not exist.");
        }

        return await repository.GetCommitAsync(commit.GetParentHash(parentIndex), cancellationToken)
            .ConfigureAwait(false);
    }
}
