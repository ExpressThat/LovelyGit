using System.Text.RegularExpressions;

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

    private int _ignoreRevision;

    private async Task RefreshIgnoreMatcherAsync(object? source = null, bool configChanged = false)
    {
        string? gitDirectory;
        string? workTreeDirectory;
        int revision;
        lock (_lock)
        {
            if (_disposed || (source is FileSystemWatcher watcher && !_watchers.Contains(watcher))) return;
            gitDirectory = _activeGitDirectory;
            workTreeDirectory = _activeWorkTreeDirectory;
            revision = ++_ignoreRevision;
        }

        if (string.IsNullOrEmpty(gitDirectory) || string.IsNullOrEmpty(workTreeDirectory)) return;

        GitIgnoreMatcher? matcher = null;
        try
        {
            // A watcher event is stronger evidence than size and timestamp equality.
            if (source != null || !_ignoreMatcherCache.TryGet(workTreeDirectory, gitDirectory, out matcher))
            {
                matcher = await GitIgnoreMatcher
                    .LoadAsync(workTreeDirectory, gitDirectory, CancellationToken.None)
                    .ConfigureAwait(false);
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or RegexParseException)
        {
            // Reconcile through Git until the ignore source is readable again.
            matcher = null;
        }

        bool reconcile;
        lock (_lock)
        {
            if (_disposed || revision != _ignoreRevision ||
                _activeWorkTreeDirectory != workTreeDirectory || _activeGitDirectory != gitDirectory) return;
            reconcile = configChanged && _ignoreMatcher != null &&
                (matcher == null || !_ignoreMatcher.HasSameConfig(matcher));
            if (matcher != null) _ignoreMatcherCache.Set(workTreeDirectory, gitDirectory, matcher);
            _ignoreMatcher = matcher;
        }

        if (reconcile) QueueInvalidation(source: source, baselineChanged: true);
    }
}
