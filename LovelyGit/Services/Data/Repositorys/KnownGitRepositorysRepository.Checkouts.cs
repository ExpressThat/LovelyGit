using ExpressThat.LovelyGit.Services.Data.Models;

namespace ExpressThat.LovelyGit.Services.Data.Repositorys;

public partial class KnownGitRepositorysRepository
{
    // Protected by _registrationGate. Hold only the path, never the global gate,
    // while Git runs hooks, prompts for a signature, or deletes a large checkout.
    private readonly HashSet<string> _busyCheckouts = new(StringComparer.Ordinal);

    private void RequireIdle(string key)
    {
        if (_busyCheckouts.Contains(key))
        {
            throw new InvalidOperationException(
                "A commit or worktree removal is already running in this folder. Wait for it to finish.");
        }
    }

    internal async Task CommitAsync(Guid id, Func<string, Task> commit)
    {
        string key;
        string path;
        KnownGitRepository saved;
        await _registrationGate.WaitAsync();
        try
        {
            saved = await FindSavedEntryAsync(id) ?? throw MissingRepositoryException();
            if (string.IsNullOrWhiteSpace(saved.Path)) throw MissingRepositoryException();
            path = saved.Path;
            key = CreatePathKey(path);
            RequireIdle(key);
            _busyCheckouts.Add(key);
        }
        finally
        {
            _registrationGate.Release();
        }

        try
        {
            await VerifyCheckoutAsync(saved).ConfigureAwait(false);
            await commit(path);
        }
        finally
        {
            await ReleaseCheckoutAsync(key);
        }
    }

    internal async Task<KnownGitRepository?> RemoveWorktreeAsync(
        string target,
        Guid? expectedId,
        Func<Task> remove)
    {
        var key = CreatePathKey(target);
        KnownGitRepository? saved;
        await _registrationGate.WaitAsync();
        try
        {
            RequireIdle(key);
            saved = await FindByPathKeyAsync(key);
            if (saved?.Id != expectedId)
            {
                throw new InvalidOperationException(
                    "The saved tab for this worktree changed. Reopen the removal dialog to review it.");
            }
            _busyCheckouts.Add(key);
        }
        finally
        {
            _registrationGate.Release();
        }

        try
        {
            if (saved != null) await VerifyCheckoutAsync(saved).ConfigureAwait(false);
            await remove();
            if (saved != null)
            {
                await _registrationGate.WaitAsync();
                try
                {
                    await RemoveCoreAsync(saved.Id);
                }
                catch (Exception exception)
                {
                    throw new InvalidOperationException(
                        "Git removed the worktree, but LovelyGit could not clear its saved tab. Refresh the list.",
                        exception);
                }
                finally
                {
                    _registrationGate.Release();
                }
            }
            return saved;
        }
        finally
        {
            await ReleaseCheckoutAsync(key);
        }
    }

    private async Task ReleaseCheckoutAsync(string key)
    {
        await _registrationGate.WaitAsync();
        try
        {
            _busyCheckouts.Remove(key);
        }
        finally
        {
            _registrationGate.Release();
        }
    }
}
