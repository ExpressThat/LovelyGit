using ExpressThat.LovelyGit.Services.Diagnostics;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

namespace ExpressThat.LovelyGit.Services.Git.Configuration;

internal sealed class NativeGitCommitIdentityReader
{
    private readonly GitCliService? _gitCliService;
    private readonly GitIdentityReadOptions? _options;

    internal NativeGitCommitIdentityReader(GitIdentityReadOptions options)
    {
        _options = options;
    }

    public NativeGitCommitIdentityReader()
    {
    }

    public NativeGitCommitIdentityReader(GitCliService gitCliService)
    {
        _gitCliService = gitCliService;
    }

    public async Task<GitCommitIdentity> ReadAsync(
        GitRepositoryPaths paths,
        CancellationToken cancellationToken,
        string? repositoryConfig = null)
    {
        using var trace = LovelyGitTrace.Time("git.identity.read");
        return await ReadAsync(
            paths,
            _options ?? GitIdentityReadOptions.CreateCurrent(GetWindowsGitRootDirectory()),
            cancellationToken, repositoryConfig)
            .ConfigureAwait(false);
    }

    internal async Task<GitCommitIdentity> ReadAsync(
        string repositoryPath,
        GitIdentityReadOptions options,
        CancellationToken cancellationToken)
    {
        GitRepositoryPaths paths;
        using (LovelyGitTrace.Time("git.identity.discovery"))
        {
            paths = await GitRepositoryDiscovery
                .ResolveRepositoryPathsAsync(repositoryPath, cancellationToken)
                .ConfigureAwait(false);
        }
        return await ReadAsync(paths, options, cancellationToken).ConfigureAwait(false);
    }

    internal static async Task<GitCommitIdentity> ReadAsync(
        GitRepositoryPaths paths,
        GitIdentityReadOptions options,
        CancellationToken cancellationToken,
        string? repositoryConfig = null)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var branchName = ReadBranchName(paths.WorktreeGitDirectory);
        var parser = new GitIdentityConfigParser(
            paths.WorktreeGitDirectory, branchName, options.HomeDirectory);
        var identity = new GitIdentityAccumulator();

        foreach (var path in options.SystemConfigPaths)
        {
            await parser.ReadAsync(
                path, GitIdentityValueSource.System, identity, cancellationToken)
                .ConfigureAwait(false);
        }

        foreach (var path in options.GlobalConfigPaths)
        {
            await parser.ReadAsync(
                path, GitIdentityValueSource.Global, identity, cancellationToken)
                .ConfigureAwait(false);
        }

        var worktreeConfigEnabled = await parser.ReadAsync(
            repositoryConfig ?? Path.Combine(paths.GitDirectory, "config"),
            GitIdentityValueSource.Repository,
            identity,
            cancellationToken,
            detectWorktreeConfig: true).ConfigureAwait(false);
        if (worktreeConfigEnabled)
        {
            await parser.ReadAsync(
                Path.Combine(paths.WorktreeGitDirectory, "config.worktree"),
                GitIdentityValueSource.Worktree,
                identity,
                cancellationToken).ConfigureAwait(false);
        }

        ApplyEnvironment(options, identity);
        return identity.Build();
    }

    private static void ApplyEnvironment(
        GitIdentityReadOptions options,
        GitIdentityAccumulator identity)
    {
        ApplyEnvironmentConfiguration(options, identity);
        var author = options.GetEnvironment("GIT_AUTHOR_NAME");
        var authorEmail = options.GetEnvironment("GIT_AUTHOR_EMAIL");
        var name = author ?? options.GetEnvironment("GIT_COMMITTER_NAME");
        var email = authorEmail ?? options.GetEnvironment("GIT_COMMITTER_EMAIL");
        if (!string.IsNullOrWhiteSpace(name))
        {
            identity.ApplyName(name, GitIdentityValueSource.Environment, author != null);
        }

        if (!string.IsNullOrWhiteSpace(email))
        {
            identity.ApplyEmail(email, GitIdentityValueSource.Environment, authorEmail != null);
        }
    }

    private string? GetWindowsGitRootDirectory()
    {
        if (_gitCliService is null)
        {
            return null;
        }

        var installation = _gitCliService.Installation;
        return installation.OperatingSystem == GitCliOperatingSystem.Windows
            ? installation.RootDirectory
            : null;
    }

    private static void ApplyEnvironmentConfiguration(
        GitIdentityReadOptions options,
        GitIdentityAccumulator identity)
    {
        if (!int.TryParse(options.GetEnvironment("GIT_CONFIG_COUNT"), out var count) || count <= 0)
        {
            return;
        }

        for (var index = 0; index < count; index++)
        {
            var key = options.GetEnvironment($"GIT_CONFIG_KEY_{index}");
            var value = options.GetEnvironment($"GIT_CONFIG_VALUE_{index}");
            if (string.IsNullOrWhiteSpace(value))
            {
                continue;
            }

            if (key?.Equals("user.name", StringComparison.OrdinalIgnoreCase) == true)
            {
                identity.ApplyName(value, GitIdentityValueSource.Environment);
            }
            else if (key?.Equals("user.email", StringComparison.OrdinalIgnoreCase) == true)
            {
                identity.ApplyEmail(value, GitIdentityValueSource.Environment);
            }
            else if (key?.Equals("author.name", StringComparison.OrdinalIgnoreCase) == true)
            {
                identity.ApplyName(value, GitIdentityValueSource.Environment, author: true);
            }
            else if (key?.Equals("author.email", StringComparison.OrdinalIgnoreCase) == true)
            {
                identity.ApplyEmail(value, GitIdentityValueSource.Environment, author: true);
            }
        }
    }

    private static string? ReadBranchName(string worktreeGitDirectory)
    {
        var path = Path.Combine(worktreeGitDirectory, "HEAD");
        if (!File.Exists(path))
        {
            return null;
        }

        var value = File.ReadAllText(path).AsSpan().Trim();
        const string prefix = "ref: refs/heads/";
        return value.StartsWith(prefix, StringComparison.Ordinal)
            ? value[prefix.Length..].ToString()
            : null;
    }

}
