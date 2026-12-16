using ExpressThat.LovelyGit.Services.Data.Repositorys;
using ExpressThat.LovelyGit.Services.Git.CommitGraph.Models;

namespace ExpressThat.LovelyGit.Services.Git.CommitGraph;

internal sealed partial class CommitFileDiffService : IDisposable
{
    private const int MaxSyntaxHighlightedCharacters = 750_000;
    private const int MaxSyntaxHighlightedLineLength = 2_000;
    private readonly ICommitFileDiffCache? _persistentCache;
    private readonly object _preparationLock = new();
    private readonly object _diffBuildGateLock = new();
    private readonly Dictionary<Guid, ActivePreparation> _activePreparations = new();
    private readonly Dictionary<CommitDiffKey, BuildGate> _diffBuildGates = new();
    private readonly CommitFileDiffSourceCache _sourceCache = new();
    private bool _disposed;

    public CommitFileDiffService(CommitGraphRepository commitGraphRepository)
    {
        _persistentCache = commitGraphRepository?.FileDiffCache;
    }

    internal CommitFileDiffService(ICommitFileDiffCache persistentCache, bool _)
    {
        _persistentCache = persistentCache;
    }

    public Task StartPreparingCommitDiffs(
        Guid repositoryId,
        CommitDetailsSource checkout,
        string commitHash,
        IReadOnlyList<CommitChangedFile> changedFiles)
    {
        lock (_preparationLock)
        {
            ThrowIfDisposed();
            if (_persistentCache == null) return Task.CompletedTask;
            if (_activePreparations.TryGetValue(repositoryId, out var previous))
            {
                if (previous.CommitHash == commitHash) return previous.Task;
                previous.CancellationTokenSource.Cancel();
            }

            var cancellation = new CancellationTokenSource();
            var token = cancellation.Token;
            // Always run cleanup, even if this request is replaced before
            // the thread pool can start it. The work itself observes the token.
            var task = Task.Run(async () =>
            {
                if (previous != null)
                {
                    try
                    {
                        await previous.Task.ConfigureAwait(false);
                    }
                    finally
                    {
                        previous.Dispose();
                    }
                }

                await PrepareCommitDiffsAsync(repositoryId, checkout, commitHash, changedFiles,
                    previous?.CommitHash, token).ConfigureAwait(false);
            });
            _activePreparations[repositoryId] = new ActivePreparation(commitHash, cancellation, task);
            return task;
        }
    }

    public Task<CommitFileDiffResponse> GetCommitFileDiffAsync(
        Guid repositoryId,
        string repositoryPath,
        string commitHash,
        string path,
        CommitDiffViewMode viewMode,
        bool ignoreWhitespace,
        CancellationToken cancellationToken) =>
        GetCommitFileDiffAsync(repositoryId, repositoryPath, commitHash, 0, path, null,
            viewMode, ignoreWhitespace, cancellationToken);

    public void CancelPreparingCommitDiffs(Guid repositoryId, string commitHash)
    {
        ActivePreparation? active = null;
        lock (_preparationLock)
        {
            if (_activePreparations.TryGetValue(repositoryId, out active)
                && string.Equals(active.CommitHash, commitHash, StringComparison.Ordinal))
            {
                _activePreparations.Remove(repositoryId);
                active.CancellationTokenSource.Cancel();
            }
            else
            {
                active = null;
            }
        }

        if (active != null)
        {
            _ = active.Task.ContinueWith(
                static (task, state) => ((ActivePreparation)state!).Dispose(),
                active,
                CancellationToken.None,
                TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
        }
    }

    public async Task CancelRepositoryPreparationAsync(Guid repositoryId, CancellationToken cancellationToken)
    {
        ActivePreparation? active = null;
        lock (_preparationLock)
        {
            if (_activePreparations.Remove(repositoryId, out active))
            {
                active.CancellationTokenSource.Cancel();
            }
        }

        if (active == null)
        {
            return;
        }

        try
        {
            await active.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        }
        catch
        {
        }
        finally
        {
            active.Dispose();
        }
    }

    public void Dispose()
    {
        StopAndWait();
    }

    public void StopAndWait()
    {
        List<ActivePreparation> active;
        lock (_preparationLock)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            active = _activePreparations.Values.ToList();
            _activePreparations.Clear();
        }

        foreach (var preparation in active)
        {
            preparation.CancellationTokenSource.Cancel();
        }

        try
        {
            Task.WaitAll(active.Select(preparation => preparation.Task).ToArray(), TimeSpan.FromSeconds(5));
        }
        catch
        {
        }

        foreach (var preparation in active)
        {
            preparation.Dispose();
        }
        _sourceCache.Clear();
    }

}
