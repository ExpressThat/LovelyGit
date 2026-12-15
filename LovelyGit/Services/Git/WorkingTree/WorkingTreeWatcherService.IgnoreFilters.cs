using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

namespace ExpressThat.LovelyGit.Services.Git.WorkingTree;

internal sealed partial class WorkingTreeWatcherService
{
    private void OnWatcherError(object sender, ErrorEventArgs eventArgs)
    {
        if (sender is not FileSystemWatcher watcher) return;
        WatchedLocation? location;
        lock (_lock)
        {
            if (_disposed || !_watchers.Contains(watcher)) return;
            location = _location;
        }
        if (location != null)
        {
            QueueLocationChange(location);
            return;
        }
        QueueInvalidation(source: sender);
    }

    private bool IsIgnoredWorkTreePath(string path)
    {
        string? workTreeDirectory;
        GitIgnoreMatcher? matcher;
        lock (_lock)
        {
            workTreeDirectory = _activeWorkTreeDirectory;
            matcher = _ignoreMatcher;
        }

        if (string.IsNullOrEmpty(workTreeDirectory) || matcher == null)
        {
            return false;
        }

        var relativePath = Path.GetRelativePath(workTreeDirectory, path).Replace('\\', '/');
        if (relativePath.StartsWith("../", StringComparison.Ordinal) ||
            relativePath.Equals("..", StringComparison.Ordinal))
        {
            return false;
        }

        if (relativePath.Equals(".git", StringComparison.Ordinal) ||
            relativePath.StartsWith(".git/", StringComparison.Ordinal))
        {
            return true;
        }

        return matcher.IsIgnored(relativePath, Directory.Exists(path));
    }

    private async Task RefreshIgnoreMatcherAsync()
    {
        string? gitDirectory;
        string? workTreeDirectory;
        lock (_lock)
        {
            gitDirectory = _activeGitDirectory;
            workTreeDirectory = _activeWorkTreeDirectory;
        }

        if (string.IsNullOrEmpty(gitDirectory) || string.IsNullOrEmpty(workTreeDirectory))
        {
            return;
        }

        if (_ignoreMatcherCache.TryGet(workTreeDirectory, gitDirectory, out var cached))
        {
            SetIgnoreMatcher(gitDirectory, workTreeDirectory, cached);
            return;
        }

        var matcher = await GitIgnoreMatcher
            .LoadAsync(workTreeDirectory, gitDirectory, CancellationToken.None)
            .ConfigureAwait(false);
        _ignoreMatcherCache.Set(workTreeDirectory, gitDirectory, matcher);
        SetIgnoreMatcher(gitDirectory, workTreeDirectory, matcher);
    }

    private void SetIgnoreMatcher(
        string gitDirectory,
        string workTreeDirectory,
        GitIgnoreMatcher? matcher)
    {
        lock (_lock)
        {
            if (string.Equals(_activeGitDirectory, gitDirectory, StringComparison.Ordinal) &&
                string.Equals(_activeWorkTreeDirectory, workTreeDirectory, StringComparison.Ordinal))
            {
                _ignoreMatcher = matcher;
            }
        }
    }
}
