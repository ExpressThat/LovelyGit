using ExpressThat.LovelyGit.Services.Git.CommitGraph.Models;

namespace ExpressThat.LovelyGit.Services.Git.CommitGraph;

internal sealed partial class CommitFileDiffService : IDisposable
{
    private async Task PrepareCommitDiffsAsync(
        Guid repositoryId,
        CommitDetailsSource checkout,
        string commitHash,
        IReadOnlyList<CommitChangedFile> changedFiles,
        string? previousCommitHash,
        CancellationToken cancellationToken)
    {
        try
        {
            await checkout.VerifyAsync(cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            if (!string.IsNullOrEmpty(previousCommitHash))
            {
                await ClearPersistentDiffsAsync(
                        repositoryId,
                        previousCommitHash,
                        cancellationToken)
                    .ConfigureAwait(false);
            }

            foreach (var file in CommitFileDiffPreparationPolicy.SelectFiles(changedFiles))
            {
                cancellationToken.ThrowIfCancellationRequested();

                await SaveMissingViewModesAsync(
                        repositoryId,
                        checkout,
                        commitHash,
                        file.Path,
                        file.OldPath,
                        cancellationToken)
                    .ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch
        {
        }
        finally
        {
            lock (_preparationLock)
            {
                if (_activePreparations.TryGetValue(repositoryId, out var active)
                    && active.CancellationTokenSource.Token == cancellationToken)
                {
                    _activePreparations.Remove(repositoryId);
                    active.Dispose();
                }
            }
        }
    }
}
