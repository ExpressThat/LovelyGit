using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

namespace ExpressThat.LovelyGit.Services.Git.Lfs;

internal sealed class NativeGitLfsStateReader
{
    private readonly GitCliService _gitCliService;

    public NativeGitLfsStateReader(GitCliService gitCliService)
    {
        _gitCliService = gitCliService;
    }

    public async Task<LfsRepositoryState> ReadAsync(
        GitRepositoryPaths paths,
        CancellationToken cancellationToken,
        LfsAttributesReader.Lookup? lookup = null)
    {
        var patterns = await ReadPatternsAsync(paths.WorkTreeDirectory, cancellationToken, lookup)
            .ConfigureAwait(false);
        return new LfsRepositoryState
        {
            IsAvailable = FindLfsExecutable(
                _gitCliService.Installation, Environment.GetEnvironmentVariable("PATH")) != null,
            IsInitialized = await HasLfsPrePushHookAsync(
                    paths.GitDirectory,
                    cancellationToken)
                .ConfigureAwait(false),
            HasTrackedPatterns = patterns.Count > 0,
            TrackedPatterns = patterns,
        };
    }

    internal static string? FindLfsExecutable(GitCliInstallation installation, string? inheritedPath)
    {
        var executableName = installation.OperatingSystem == GitCliOperatingSystem.Windows
            ? "git-lfs.exe"
            : "git-lfs";
        foreach (var directory in installation.PathDirectories)
        {
            var candidate = Path.Combine(directory, executableName);
            if (File.Exists(candidate)) return candidate;
        }

        // Git also searches its helper directory and the PATH inherited by GitCliService.
        var helpers = installation.OperatingSystem == GitCliOperatingSystem.Windows
            ? Path.Combine(installation.RootDirectory, "mingw64", "libexec", "git-core")
            : Path.Combine(installation.RootDirectory, "libexec", "git-core");
        var helper = Path.Combine(helpers, executableName);
        if (File.Exists(helper)) return helper;
        if (string.IsNullOrWhiteSpace(inheritedPath)) return null;
        foreach (var segment in inheritedPath.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var directory = segment.Trim().Trim('"');
            if (!Path.IsPathFullyQualified(directory)) continue;
            var candidate = Path.Combine(directory, executableName);
            if (File.Exists(candidate)) return candidate;
        }
        return null;
    }

    internal static Task<List<string>> ReadPatternsAsync(
        string repositoryPath,
        CancellationToken cancellationToken,
        LfsAttributesReader.Lookup? lookup = null)
        => new LfsAttributesReader(lookup).ReadAsync(repositoryPath, cancellationToken);

    private static async Task<bool> HasLfsPrePushHookAsync(
        string gitDirectory,
        CancellationToken cancellationToken)
    {
        var hookPath = Path.Combine(gitDirectory, "hooks", "pre-push");
        if (!File.Exists(hookPath)) return false;

        var hook = await File.ReadAllTextAsync(hookPath, cancellationToken)
            .ConfigureAwait(false);
        return hook.Contains("git lfs pre-push", StringComparison.OrdinalIgnoreCase);
    }

}
