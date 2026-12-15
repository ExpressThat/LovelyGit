namespace ExpressThat.LovelyGit.Services.Git.WorkingTree;

internal sealed partial class GitIgnoreMatcher
{
    private readonly List<GitIgnoreRule> _rules = [];
    private readonly GitIgnoreMatcher? _parent;
    private readonly bool _ignoreCase;
    private string? _configuredExcludes;
    private GitIgnoreSourceStamp[] _sourceStamps = [];

    private GitIgnoreMatcher(bool ignoreCase, GitIgnoreMatcher? parent = null)
    {
        _ignoreCase = ignoreCase;
        _parent = parent;
    }

    public static async Task<GitIgnoreMatcher> LoadAsync(
        string workTreeDirectory,
        string gitDirectory,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var sources = new List<GitIgnoreSourceStamp>();
        var repositoryConfig = Path.Combine(gitDirectory, "config");
        var userConfig = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".gitconfig");
        sources.Add(GitIgnoreSourceStamp.Read(repositoryConfig));
        sources.Add(GitIgnoreSourceStamp.Read(userConfig));
        var local = await GitIgnoreConfigValueReader.ReadAsync(repositoryConfig, cancellationToken).ConfigureAwait(false);
        var global = local is { ExcludesFile: not null, IgnoreCase: not null }
            ? default
            : await GitIgnoreConfigValueReader.ReadAsync(userConfig, cancellationToken).ConfigureAwait(false);
        var matcher = new GitIgnoreMatcher(local.IgnoreCase ?? global.IgnoreCase ?? false);
        var excludes = local.ExcludesFile ?? global.ExcludesFile;
        matcher._configuredExcludes = excludes;
        if (!string.IsNullOrWhiteSpace(excludes))
        {
            await AddSourceAsync(ExpandPath(excludes)).ConfigureAwait(false);
        }

        await AddSourceAsync(Path.Combine(gitDirectory, "info", "exclude")).ConfigureAwait(false);
        await AddSourceAsync(Path.Combine(workTreeDirectory, ".gitignore")).ConfigureAwait(false);
        matcher._sourceStamps = sources.ToArray();
        return matcher;

        async Task AddSourceAsync(string path)
        {
            var stamp = GitIgnoreSourceStamp.Read(path);
            sources.Add(stamp);
            if (stamp.Exists && !IsLinkedIgnoreFile(path))
                await matcher.LoadRulesFromFileAsync(path, string.Empty, matcher._rules, cancellationToken)
                    .ConfigureAwait(false);
        }
    }

    internal bool HasSameConfig(GitIgnoreMatcher other) =>
        _ignoreCase == other._ignoreCase && _configuredExcludes == other._configuredExcludes;

    // A pending sibling retains its own parent rules even when another subtree loads overrides.
    internal async ValueTask<GitIgnoreMatcher> ForDirectoryAsync(
        string directory,
        string relativeDirectory,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var path = Path.Combine(directory, ".gitignore");
        if (!File.Exists(path) || IsLinkedIgnoreFile(path)) return this;
        var child = new GitIgnoreMatcher(_ignoreCase, this);
        await child.LoadRulesFromFileAsync(path, relativeDirectory, child._rules, cancellationToken)
            .ConfigureAwait(false);
        return child;
    }

    public async Task LoadRulesForDirectoryAsync(
        string workTreeDirectory,
        string relativeDirectory,
        CancellationToken cancellationToken)
    {
        relativeDirectory = NormalizePath(relativeDirectory);
        if (string.IsNullOrEmpty(relativeDirectory))
        {
            return;
        }

        var gitIgnorePath = Path.Combine(workTreeDirectory, relativeDirectory.Replace('/', Path.DirectorySeparatorChar), ".gitignore");
        if (File.Exists(gitIgnorePath) && !IsLinkedIgnoreFile(gitIgnorePath))
        {
            await LoadRulesFromFileAsync(gitIgnorePath, relativeDirectory, _rules, cancellationToken).ConfigureAwait(false);
        }
    }

    private static bool IsLinkedIgnoreFile(string path) =>
        Path.GetFileName(path) == ".gitignore" && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;

    public bool IsIgnored(string relativePath, bool isDirectory)
    {
        var path = NormalizePath(relativePath).AsSpan();
        var start = 0;
        while (start < path.Length)
        {
            var length = path[start..].IndexOf('/');
            if (length < 0) break;
            var end = start + length;
            if (IsIgnoredEntry(path[..end], true)) return true;
            start = end + 1;
        }
        return IsIgnoredEntry(path, isDirectory);
    }

    // The directory walker already pruned excluded parents. Resolve only this entry,
    // checking the closest ignore file first and its last matching rule first.
    internal bool IsIgnoredEntry(ReadOnlySpan<char> path, bool isDirectory)
    {
        for (var scope = this; scope != null; scope = scope._parent)
        {
            for (var i = scope._rules.Count - 1; i >= 0; i--)
            {
                var rule = scope._rules[i];
                if (rule.IsMatch(path, isDirectory)) return !rule.IsNegation;
            }
        }
        return false;
    }
}
