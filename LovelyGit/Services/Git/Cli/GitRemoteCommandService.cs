using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.WorkingTree;

namespace ExpressThat.LovelyGit.Services.Git.Cli;

internal delegate ValueTask<GitRepositoryPaths> ResolveRemoteCheckout(CancellationToken cancellationToken);

internal sealed partial class GitRemoteCommandService
{
    private const string PullCheckoutWorkerCount = "checkout.workers=8";
    internal delegate Task RunGit(
        string directory, IReadOnlyList<string> arguments, CancellationToken cancellationToken);

    private readonly RunGit _runGit;

    public GitRemoteCommandService(GitCliService gitCliService)
    {
        _runGit = (directory, arguments, token) => ExecuteAsync(gitCliService, directory, arguments, token);
    }

    internal GitRemoteCommandService(RunGit runGit) => _runGit = runGit;

    public Task FetchAsync(
        ResolveRemoteCheckout resolve,
        string? remoteName,
        bool prune,
        CancellationToken cancellationToken)
    {
        return RunRemoteCommandAsync(
            resolve,
            BuildFetchArguments(remoteName, prune),
            cancellationToken);
    }

    internal static IReadOnlyList<string> BuildFetchArguments(string? remoteName, bool prune)
    {
        IReadOnlyList<string> arguments = string.IsNullOrWhiteSpace(remoteName)
            ? ["fetch", "--all"]
            : ["fetch"];
        if (prune)
        {
            arguments = arguments.Concat(["--prune"]).ToArray();
        }
        return AddRemote(arguments, remoteName);
    }

    public Task PullAsync(
        ResolveRemoteCheckout resolve,
        GitPullMode mode,
        string? remoteName,
        CancellationToken cancellationToken)
    {
        return RunRemoteCommandAsync(
            resolve,
            BuildPullArguments(mode, remoteName),
            cancellationToken);
    }

    internal static IReadOnlyList<string> BuildPullArguments(
        GitPullMode mode,
        string? remoteName)
    {
        IReadOnlyList<string> arguments = mode switch
        {
            GitPullMode.Rebase => ["-c", PullCheckoutWorkerCount, "pull", "--quiet", "--rebase"],
            GitPullMode.FastForwardOnly => ["-c", PullCheckoutWorkerCount, "pull", "--quiet", "--ff-only"],
            _ => ["-c", PullCheckoutWorkerCount, "pull", "--quiet"],
        };
        return AddRemote(arguments, remoteName);
    }

    public Task PushAsync(
        ResolveRemoteCheckout resolve,
        GitPushMode mode,
        string? remoteName,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<string> arguments = mode == GitPushMode.ForceWithLease
            ? ["push", "--force-with-lease"]
            : ["push"];
        return RunRemoteCommandAsync(
            resolve,
            AddRemote(arguments, remoteName),
            cancellationToken);
    }

    internal static IReadOnlyList<string> AddRemote(
        IReadOnlyList<string> arguments,
        string? remoteName)
    {
        if (string.IsNullOrWhiteSpace(remoteName))
        {
            return arguments;
        }

        if (!GitRemoteNameValidator.IsValidRemoteName(remoteName))
        {
            throw new ArgumentException("Remote name is not valid.", nameof(remoteName));
        }

        return arguments.Concat([remoteName.Trim()]).ToArray();
    }

    private async Task RunRemoteCommandAsync(
        ResolveRemoteCheckout resolve,
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        var repositoryPaths = await resolve(cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();

        await _runGit(repositoryPaths.WorkTreeDirectory, arguments, cancellationToken).ConfigureAwait(false);
    }

    internal static async Task ExecuteAsync(
        GitCliService git,
        string directory,
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        var result = await git
            .ExecuteBufferedAsync(
                arguments,
                directory,
                validateExitCode: false,
                cancellationToken)
            .ConfigureAwait(false);

        if (result.ExitCode == 0 || (result.ExitCode == 5 && arguments is ["config", "--unset-all", _]))
        {
            return;
        }

        var message = BestErrorLine(result.StandardError)
            ?? BestErrorLine(result.StandardOutput)
            ?? "Git remote command failed.";
        throw new InvalidOperationException(message);
    }

    private static string? BestErrorLine(string text)
    {
        string? fallback = null;
        foreach (var line in text.AsSpan().EnumerateLines())
        {
            var trimmed = line.Trim();
            if (trimmed.IsEmpty)
            {
                continue;
            }

            fallback ??= trimmed.ToString();
            if (trimmed.Contains("rejected", StringComparison.OrdinalIgnoreCase)
                || trimmed.StartsWith("fatal:", StringComparison.OrdinalIgnoreCase)
                || trimmed.StartsWith("error:", StringComparison.OrdinalIgnoreCase))
            {
                return trimmed.ToString();
            }
        }

        return fallback;
    }
}
