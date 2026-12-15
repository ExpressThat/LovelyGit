using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Refs;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Remotes;

namespace ExpressThat.LovelyGit.Services.Git.Cli;

internal enum GitTransfer
{
    Fetch,
    Pull,
    Push,
}

internal static class GitRemoteDestination
{
    internal delegate Task<string> ReadConfig(string directory, CancellationToken token);

    // A missing remote name is also a valid relative path to Git. Never pass an
    // unverified name to a transfer, even when it comes from branch.*.remote.
    public static async ValueTask<GitRepositoryPaths> ResolveAsync(
        ResolveSavedCheckout resolve, string? name, GitTransfer transfer, ReadConfig readConfig, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var paths = await resolve(token).ConfigureAwait(false);
        var snapshot = await TransferConfigSnapshot.ReadAsync(paths, token).ConfigureAwait(false);
        var explicitName = !string.IsNullOrWhiteSpace(name);
        var branch = explicitName || transfer == GitTransfer.Fetch
            ? null
            : GitHeadReader.ReadBranchName(paths.WorktreeGitDirectory, token);
        if (!explicitName || !await GitRemoteUrlCheck.HasSimpleUrlAsync(paths.GitDirectory, name!, token)
                .ConfigureAwait(false))
        {
            // Git handles conditional includes, worktree config, global push defaults
            // and syntax outside the native reader's deliberately small fast path.
            var config = await readConfig(paths.WorkTreeDirectory, token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            RequireDestination(config, branch, explicitName ? name : null, transfer);
        }
        await resolve.RecheckAsync(paths, token).ConfigureAwait(false);
        await snapshot.EnsureCurrentAsync(paths, token).ConfigureAwait(false);
        if (!explicitName && transfer != GitTransfer.Fetch &&
            branch != GitHeadReader.ReadBranchName(paths.WorktreeGitDirectory, token))
            throw new InvalidOperationException("The current branch changed. Review the remote before trying again.");
        return paths;
    }

    internal static void RequireDestination(
        string config, string? branch, string? requested, GitTransfer transfer)
    {
        var remotes = new Dictionary<string, Endpoint>(StringComparer.Ordinal);
        string? upstream = null;
        string? branchPush = null;
        string? defaultPush = null;
        var upstreamKey = $"branch.{branch}.remote";
        var pushKey = $"branch.{branch}.pushremote";
        var text = config.AsSpan();
        foreach (var range in text.Split('\0'))
        {
            var entry = text[range];
            if (entry.IsEmpty) continue;
            var separator = entry.IndexOf('\n');
            var key = separator < 0 ? entry : entry[..separator];
            var value = separator < 0 ? default : entry[(separator + 1)..];
            if (branch != null && key.SequenceEqual(upstreamKey)) upstream = value.ToString();
            else if (branch != null && key.SequenceEqual(pushKey)) branchPush = value.ToString();
            else if (key.SequenceEqual("remote.pushdefault")) defaultPush = value.ToString();
            else if (key.StartsWith("remote.", StringComparison.Ordinal))
            {
                var end = key.LastIndexOf('.');
                if (end <= "remote.".Length) continue;
                var remote = key["remote.".Length..end].ToString();
                var property = key[(end + 1)..];
                remotes.TryGetValue(remote, out var endpoint);
                if (property.SequenceEqual("url")) endpoint.Fetch = !value.IsWhiteSpace();
                if (property.SequenceEqual("pushurl")) endpoint.Push = !value.IsWhiteSpace();
                if (property is "skipdefaultupdate" or "skipfetchall")
                    endpoint.Skip = separator < 0 || IsTrue(value);
                remotes[remote] = endpoint;
            }
        }

        if (requested == null && transfer == GitTransfer.Fetch)
        {
            if (remotes.Count == 0)
                throw new InvalidOperationException("No remotes are configured. Open Manage remotes to add one.");
            var available = false;
            foreach (var (remote, endpoint) in remotes)
            {
                if (endpoint.Skip) continue;
                if (!endpoint.Fetch) throw Unavailable(remote);
                available = true;
            }
            if (!available)
                throw new InvalidOperationException("All remotes are excluded from Fetch All. Check the Git configuration.");
            return;
        }

        var selected = requested ?? (transfer == GitTransfer.Push ? branchPush ?? defaultPush : null) ?? upstream;
        // A dot explicitly names this repository for local branch tracking.
        if (requested == null && selected == ".") return;
        selected ??= remotes.Count == 1 ? remotes.Keys.First() : "origin";
        if (!remotes.TryGetValue(selected, out var target) ||
            !(target.Fetch || transfer == GitTransfer.Push && target.Push))
            throw Unavailable(selected);
    }

    private static bool IsTrue(ReadOnlySpan<char> value) =>
        value.SequenceEqual("1") || value.Equals("true", StringComparison.OrdinalIgnoreCase) ||
        value.Equals("yes", StringComparison.OrdinalIgnoreCase) || value.Equals("on", StringComparison.OrdinalIgnoreCase);

    private static InvalidOperationException Unavailable(string name)
    {
        // A malformed selector can itself be a URL. Keep credentials out of the error.
        var label = GitRemoteNameValidator.IsValidRemoteName(name) && !name.Contains('@')
            ? $"Remote '{name}'" : "The selected remote";
        return new InvalidOperationException($"{label} is unavailable. Open Manage remotes and check its URL before retrying.");
    }

    private struct Endpoint
    {
        public bool Fetch;
        public bool Push;
        public bool Skip;
    }
}
