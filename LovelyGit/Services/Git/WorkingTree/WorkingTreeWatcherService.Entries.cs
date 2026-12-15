using System.Diagnostics;

namespace ExpressThat.LovelyGit.Services.Git.WorkingTree;

internal sealed partial class WorkingTreeWatcherService
{
    internal int WatcherCount
    {
        get
        {
            lock (_lock)
            {
                return _watchers.Count + (_location?.Parent == null ? 0 : 1)
                    + (_location?.Metadata == null ? 0 : 1);
            }
        }
    }

    private void EnsureParentWatch(WatchedLocation location)
    {
        if (location.Parent != null || !Path.IsPathFullyQualified(location.Path)) return;
        var path = Path.TrimEndingDirectorySeparator(location.Path);
        if (Path.GetDirectoryName(path) is { } parent)
        {
            location.Parent = WatchEntry(location, parent, Path.GetFileName(path), NotifyFilters.DirectoryName);
        }
    }

    // Only while offline. A normal checkout already covers its .git entry
    // through the recursive watch and needs no extra open directory handle.
    private void WatchForMetadata(WatchedLocation location)
    {
        location.Metadata ??= WatchEntry(location, location.Path, ".git",
            NotifyFilters.DirectoryName | NotifyFilters.FileName);
    }

    private FileSystemWatcher? WatchEntry(WatchedLocation location, string parent, string name,
        NotifyFilters filters)
    {
        if (!Directory.Exists(parent)) return null;
        FileSystemWatcher? watcher = null;
        try
        {
            watcher = new FileSystemWatcher(parent, name) { NotifyFilter = filters };
            watcher.Created += (_, _) => QueueLocationChange(location);
            watcher.Deleted += (_, _) => QueueLocationChange(location);
            watcher.Renamed += (_, _) => QueueLocationChange(location);
            watcher.Error += (_, _) => QueueLocationChange(location, watcher);
            watcher.EnableRaisingEvents = true;
            return watcher;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
        {
            watcher?.Dispose();
            Trace.TraceWarning("Could not watch repository entry: {0}", error.Message);
            return null;
        }
    }

    private void QueueLocationChange(WatchedLocation location, FileSystemWatcher? failed = null)
    {
        lock (_lock)
        {
            if (_disposed || _location != location) return;
            if (failed != null)
            {
                if (location.Parent == failed) location.Parent = null;
                else if (location.Metadata == failed) location.Metadata = null;
                else return;
                failed.Dispose();
            }
            if (location.Pending) return;
            location.Pending = true;
        }
        _ = RefreshLocationAsync(location);
    }

    private bool IsMetadataMove(object sender, FileSystemEventArgs args)
    {
        if (args.ChangeType == WatcherChangeTypes.Changed ||
            (args.Name != ".git" && args is not RenamedEventArgs { OldName: ".git" })) return false;
        lock (_lock)
        {
            if (_location == null || sender is not FileSystemWatcher watcher ||
                !_watchers.Contains(watcher) || watcher.Path != _activeWorkTreeDirectory) return false;
            QueueLocationChange(_location);
            return true;
        }
    }
}
