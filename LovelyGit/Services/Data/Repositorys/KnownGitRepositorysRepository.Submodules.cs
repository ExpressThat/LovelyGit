using ExpressThat.LovelyGit.Services.Data.Models;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.Submodules;

namespace ExpressThat.LovelyGit.Services.Data.Repositorys;

public partial class KnownGitRepositorysRepository
{
    internal Task ManageSubmoduleAsync(
        Guid id, string path, SubmoduleAction action, Func<ResolveSavedCheckout, Task> operation)
    {
        var relative = SubmoduleSelection.Normalize(path);
        return WithCheckoutAsync(id, async parent =>
        {
            var key = CreatePathKey(Path.Combine(parent.Path!, relative));
            KnownGitRepository? child;
            await _registrationGate.WaitAsync().ConfigureAwait(false);
            try
            {
                RequireIdle(key);
                child = await FindByPathKeyAsync(key).ConfigureAwait(false);
                if (child != null && action == SubmoduleAction.Deinitialize)
                    throw new InvalidOperationException(
                        "Close the submodule's own tab before removing its checkout.");
                _busyCheckouts.Add(key);
            }
            finally
            {
                _registrationGate.Release();
            }

            try
            {
                await operation(async token =>
                {
                    var paths = await ResolveSavedAsync(parent, token).ConfigureAwait(false);
                    if (child != null) await ResolveSavedAsync(child, token).ConfigureAwait(false);
                    return paths;
                }).ConfigureAwait(false);
            }
            finally
            {
                await ReleaseCheckoutAsync(key).ConfigureAwait(false);
            }
        });
    }
}
