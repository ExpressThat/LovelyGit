using ExpressThat.LovelyGit.Services.Git.Cli;

namespace ExpressThat.LovelyGit.Services.Data.Repositorys;

public partial class KnownGitRepositorysRepository
{
    internal Task CreateWorktreeAsync(Guid id, string destination, Func<ResolveSavedCheckout, Task> create) =>
        WithVerifiedCheckoutAsync(id, async resolve =>
        {
            var key = CreatePathKey(destination);
            await _registrationGate.WaitAsync().ConfigureAwait(false);
            try
            {
                RequireIdle(key);
                // A disconnected saved checkout can look exactly like a new empty path.
                if (await FindByPathKeyAsync(key).ConfigureAwait(false) != null)
                    throw new InvalidOperationException(
                        "This destination belongs to a saved repository. Choose another folder.");
                _busyCheckouts.Add(key);
            }
            finally
            {
                _registrationGate.Release();
            }

            try
            {
                await create(resolve).ConfigureAwait(false);
            }
            finally
            {
                await ReleaseCheckoutAsync(key).ConfigureAwait(false);
            }
        });
}
