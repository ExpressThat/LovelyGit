using System.Text.RegularExpressions;

namespace ExpressThat.LovelyGit.Services.Git.WorkingTree;

internal sealed partial class WorkingTreeWatcherService
{
    internal enum PathHandling { Observe, Ignore, Refresh }

    private sealed record ParentDecision(string Directory, GitIgnoreMatcher? Matcher, PathHandling Handling);
    private ParentDecision? _lastParent;
    private int _pathGeneration;

    // Called under _lock. A filesystem probe finishing after invalidation must not repopulate the cache.
    private void ForgetParentCore()
    {
        _lastParent = null;
        _pathGeneration++;
    }

    internal PathHandling ClassifyWorkTreePath(string path)
    {
        string? root;
        GitIgnoreMatcher? matcher;
        ParentDecision? previous;
        int generation;
        lock (_lock)
        {
            root = _activeWorkTreeDirectory;
            matcher = _ignoreMatcher;
            previous = _lastParent;
            generation = _pathGeneration;
        }

        if (string.IsNullOrEmpty(root)) return PathHandling.Refresh;
        var prefix = Path.TrimEndingDirectorySeparator(root.AsSpan());
        var full = path.AsSpan();
        if (!full.StartsWith(prefix, PathComparison) || full.Length <= prefix.Length ||
            full[prefix.Length] != Path.DirectorySeparatorChar) return PathHandling.Refresh;
        var suffix = full[(prefix.Length + 1)..];
        Span<char> normalized = suffix.Length <= 260 ? stackalloc char[suffix.Length] : new char[suffix.Length];
        suffix.Replace(normalized, '\\', '/');
        if (normalized.SequenceEqual(".git") || normalized.StartsWith(".git/", PathComparison))
            return PathHandling.Ignore;

        try
        {
            var parent = Path.GetDirectoryName(full);
            if (parent.Length > prefix.Length)
            {
                var handling = previous != null && previous.Matcher == matcher &&
                               parent.Equals(previous.Directory, PathComparison)
                    ? previous.Handling
                    : CheckParents(root, normalized, parent, matcher, generation);
                if (handling != PathHandling.Observe) return handling;
            }

            if (matcher == null) return PathHandling.Observe;
            var ignoreFile = matcher.IsIgnoredEntry(normalized, false);
            var ignoreDirectory = matcher.IsIgnoredEntry(normalized, true);
            var ignored = ignoreFile == ignoreDirectory || !Directory.Exists(path) ? ignoreFile : ignoreDirectory;
            return ignored ? PathHandling.Ignore : PathHandling.Observe;
        }
        catch (RegexMatchTimeoutException)
        {
            return PathHandling.Refresh;
        }
    }

    private PathHandling CheckParents(
        string root, ReadOnlySpan<char> relative, ReadOnlySpan<char> parent, GitIgnoreMatcher? matcher, int generation)
    {
        // A local rule can override the root. Leave these paths to the debounced status read.
        var handling = PathHandling.Observe;
        for (var slash = relative.IndexOf('/'); slash >= 0;)
        {
            if (matcher?.IsIgnoredEntry(relative[..slash], true) == true) return PathHandling.Ignore;
            var directory = Path.Join(root, relative[..slash]);
            if (File.Exists(Path.Combine(directory, ".gitignore")) || Path.Exists(Path.Combine(directory, ".git")))
            {
                handling = PathHandling.Refresh;
                break;
            }

            var next = relative[(slash + 1)..].IndexOf('/');
            if (next < 0) break;
            slash += next + 1;
        }

        lock (_lock)
        {
            if (_pathGeneration == generation)
                _lastParent = new ParentDecision(parent.ToString(), matcher, handling);
        }
        return handling;
    }
}
