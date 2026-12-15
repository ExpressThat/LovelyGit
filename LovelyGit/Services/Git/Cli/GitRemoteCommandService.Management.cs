using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Remotes;

namespace ExpressThat.LovelyGit.Services.Git.Cli;

internal sealed partial class GitRemoteCommandService
{
    public async Task AddAsync(
        ResolveRemoteCheckout resolve,
        string name,
        string url,
        string? pushUrl,
        CancellationToken cancellationToken)
    {
        var remote = NormalizeName(name);
        var fetch = NormalizeUrl(url, nameof(url));
        var push = NormalizeOptionalUrl(pushUrl, nameof(pushUrl));
        await RunRemoteCommandAsync(
            resolve,
            ["remote", "add", remote, fetch],
            cancellationToken).ConfigureAwait(false);
        try
        {
            if (push != null && !push.Equals(fetch, StringComparison.Ordinal))
            {
                await SetPushUrlAsync(resolve, remote, push, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (Exception error)
        {
            // A failed push URL should leave the user able to retry the add.
            // Never delete refs or roll back a remote another writer has changed.
            try
            {
                await UndoAddAsync(resolve, remote, fetch).ConfigureAwait(false);
            }
            catch (Exception rollback)
            {
                throw PartialChange(remote, error, rollback);
            }
            throw;
        }
    }

    public async Task UpdateAsync(
        ResolveRemoteCheckout resolve,
        string name,
        string newName,
        string url,
        string? pushUrl,
        CancellationToken cancellationToken)
    {
        var current = NormalizeName(name);
        var next = NormalizeName(newName);
        var fetch = NormalizeUrl(url, nameof(url));
        var push = NormalizeOptionalUrl(pushUrl, nameof(pushUrl));
        var paths = await resolve(cancellationToken).ConfigureAwait(false);
        var existing = await GitRemoteConfigReader
            .ReadRemoteAsync(paths.GitDirectory, current, cancellationToken)
            .ConfigureAwait(false);
        if (existing == null)
        {
            throw new InvalidOperationException($"Remote '{current}' was not found.");
        }
        var changed = false;
        try
        {
            if (!current.Equals(next, StringComparison.Ordinal))
            {
                await RunRemoteCommandAsync(
                    resolve, ["remote", "rename", current, next], cancellationToken).ConfigureAwait(false);
                changed = true;
            }

            if (!existing.Url.Equals(fetch, StringComparison.Ordinal))
            {
                await RunRemoteCommandAsync(
                    resolve, ["remote", "set-url", next, fetch], cancellationToken).ConfigureAwait(false);
                changed = true;
            }

            var desiredPush = push == null || push.Equals(fetch, StringComparison.Ordinal) ? null : push;
            if (string.Equals(existing.PushUrl, desiredPush, StringComparison.Ordinal)) return;
            if (desiredPush == null)
                await ClearPushUrlAsync(resolve, next, cancellationToken).ConfigureAwait(false);
            else
                await SetPushUrlAsync(resolve, next, desiredPush, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception error) when (changed)
        {
            throw PartialChange(next, error);
        }
    }

    public Task RemoveAsync(
        ResolveRemoteCheckout resolve,
        string name,
        CancellationToken cancellationToken) =>
        RunRemoteCommandAsync(
            resolve,
            ["remote", "remove", NormalizeName(name)],
            cancellationToken);

    private Task SetPushUrlAsync(
        ResolveRemoteCheckout resolve,
        string name,
        string pushUrl,
        CancellationToken cancellationToken) =>
        RunRemoteCommandAsync(
            resolve,
            ["remote", "set-url", "--push", name, pushUrl],
            cancellationToken);

    private Task ClearPushUrlAsync(
        ResolveRemoteCheckout resolve,
        string name,
        CancellationToken cancellationToken) =>
        RunRemoteCommandAsync(
            resolve,
            ["config", "--unset-all", $"remote.{name}.pushurl"],
            cancellationToken);

    private async Task UndoAddAsync(ResolveRemoteCheckout resolve, string name, string fetch)
    {
        var paths = await resolve(CancellationToken.None).ConfigureAwait(false);
        if (!await GitRemoteAddCheck.IsUnchangedAsync(paths.GitDirectory, name, fetch).ConfigureAwait(false))
            throw new InvalidOperationException("The remote configuration changed. Cleanup was skipped.");

        await RunRemoteCommandAsync(
            resolve, ["config", "--local", "--remove-section", $"remote.{name}"], CancellationToken.None)
            .ConfigureAwait(false);
    }

    private static Exception PartialChange(string name, Exception error, Exception? rollback = null)
    {
        var message = $"Remote '{name}' was partly changed. Reopen Manage remotes and review it before retrying. {error.Message}";
        if (rollback != null) message += $" Cleanup failed. {rollback.Message}";
        return error is OperationCanceledException cancelled
            ? new OperationCanceledException(message, cancelled, cancelled.CancellationToken)
            : new InvalidOperationException(message, error);
    }

    private static string NormalizeName(string name) =>
        GitRemoteNameValidator.IsValidRemoteName(name)
            ? name.Trim()
            : throw new ArgumentException("Remote name is not valid.", nameof(name));

    private static string NormalizeUrl(string url, string parameterName)
    {
        var normalized = url.Trim();
        if (normalized.Length == 0 || normalized[0] == '-' || normalized.IndexOfAny(['\r', '\n', '\0']) >= 0)
        {
            throw new ArgumentException("Remote URL is not valid.", parameterName);
        }

        return normalized;
    }

    private static string? NormalizeOptionalUrl(string? url, string parameterName) =>
        string.IsNullOrWhiteSpace(url) ? null : NormalizeUrl(url, parameterName);
}
