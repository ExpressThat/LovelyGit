using ExpressThat.LovelyGit.Services.Data.Models;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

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
                "Another Git operation is already running in this folder. Wait for it to finish.");
        }
    }

    internal Task CommitAsync(Guid id, Func<ResolveSavedCheckout, Task> commit) =>
        WithCheckoutAsync(id, async saved =>
        {
            await VerifyCheckoutAsync(saved).ConfigureAwait(false);
            await commit(token => ResolveSavedAsync(saved, token)).ConfigureAwait(false);
        });

    internal Task WithVerifiedCheckoutAsync(Guid id, Func<ResolveSavedCheckout, Task> operation) =>
        WithCheckoutAsync(id, saved => operation(token => ResolveSavedAsync(saved, token)));

    internal Task<T> WithVerifiedCheckoutAsync<T>(Guid id, Func<ResolveSavedCheckout, Task<T>> operation) =>
        WithCheckoutAsync(id, saved => operation(token => ResolveSavedAsync(saved, token)));

    // One resolver per read. Defer lookup until the caller has installed cancellation,
    // then keep checking the same saved entry without reserving it against edits.
    internal ResolveSavedCheckout CreateReadResolver(Guid id)
    {
        KnownGitRepository? saved = null;
        return async token =>
        {
            token.ThrowIfCancellationRequested();
            saved ??= await FindSavedEntryAsync(id).ConfigureAwait(false) ?? throw MissingRepositoryException();
            return await ResolveSavedAsync(saved, token).ConfigureAwait(false);
        };
    }

    // A background status refresh must not reserve the checkout or block a user edit.
    internal async Task<T> ReadVerifiedCheckoutAsync<T>(Guid id, Func<GitRepositoryPaths, Task<T>> read)
    {
        var resolve = CreateReadResolver(id);
        var paths = await resolve(default).ConfigureAwait(false);
        var result = await read(paths).ConfigureAwait(false);
        await resolve.RecheckAsync(paths, default).ConfigureAwait(false);
        return result;
    }

    // Git can run several times for one edit. Resolve the original saved
    // checkout immediately before each step, including any compensating command.
    private async ValueTask<GitRepositoryPaths> ResolveSavedAsync(KnownGitRepository saved, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var (error, paths) = await RepositoryRootCheck.InspectAsync(saved.Path).ConfigureAwait(false);
        if (paths == null) throw new InvalidOperationException(error);
        var mismatch = await BindOrCompareAsync(saved, paths).ConfigureAwait(false);
        if (mismatch != null) throw new InvalidOperationException(mismatch);
        token.ThrowIfCancellationRequested();
        return paths;
    }

    private Task WithCheckoutAsync(Guid id, Func<KnownGitRepository, Task> operation) =>
        WithCheckoutAsync(id, async saved =>
        {
            await operation(saved).ConfigureAwait(false);
            return true;
        });

    private async Task<T> WithCheckoutAsync<T>(Guid id, Func<KnownGitRepository, Task<T>> operation)
    {
        string key;
        KnownGitRepository saved;
        await _registrationGate.WaitAsync();
        try
        {
            saved = await FindSavedEntryAsync(id) ?? throw MissingRepositoryException();
            if (string.IsNullOrWhiteSpace(saved.Path)) throw MissingRepositoryException();
            key = CreatePathKey(saved.Path);
            RequireIdle(key);
            _busyCheckouts.Add(key);
        }
        finally
        {
            _registrationGate.Release();
        }

        try
        {
            return await operation(saved).ConfigureAwait(false);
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
