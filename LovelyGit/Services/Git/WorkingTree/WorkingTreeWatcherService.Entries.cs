using System.Diagnostics;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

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
                    + (_location?.Recovery.Count ?? 0);
            }
        }
    }

    private void EnsureParentWatch(WatchedLocation location)
    {
        if (location.Parent != null || !Path.IsPathFullyQualified(location.Path)) return;
        var path = Path.TrimEndingDirectorySeparator(location.Path);
        if (Path.GetDirectoryName(path) is { } parent)
        {
            location.Parent = WatchEntry(location, parent, NotifyFilters.DirectoryName, false, Path.GetFileName(path));
        }
    }

    // During recovery, keep only the watches needed to notice the missing inputs.
    // Avoid a handle inside a normal checkout on Windows so it can still move.
    private void WatchForMetadata(WatchedLocation location, GitRepositoryPaths? paths = null)
    {
        if (location.Recovery.Count != 0) return;
        var marker = Path.Combine(location.Path, ".git");
        if (Directory.Exists(marker))
        {
            Track(location.Path, true, ".git", Path.Combine(".git", "HEAD"), Path.Combine(".git", "objects"));
            return;
        }

        Track(location.Path, false, ".git");
        if (paths == null || !File.Exists(marker)) return;
        var admin = paths.WorktreeGitDirectory;
        var common = paths.GitDirectory;
        if (admin.Equals(common, PathComparison))
            TrackExternal(admin, "HEAD", "commondir", "objects");
        else
        {
            TrackExternal(admin, "HEAD", "commondir");
            TrackExternal(common, "objects");
        }

        void TrackExternal(string directory, params string[] names)
        {
            if (Directory.Exists(directory)) Track(directory, false, names);
            else if (Path.GetDirectoryName(directory) is { } parent)
                Track(parent, false, Path.GetFileName(directory));
        }

        void Track(string parent, bool recursive, params string[] names)
        {
            var filters = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite;
            var watcher = WatchEntry(location, parent, filters, recursive, names);
            if (watcher != null) location.Recovery.Add(watcher);
        }
    }

    private FileSystemWatcher? WatchEntry(WatchedLocation location, string parent, NotifyFilters filters,
        bool recursive, params string[] names)
    {
        if (!Directory.Exists(parent)) return null;
        FileSystemWatcher? watcher = null;
        try
        {
            watcher = new FileSystemWatcher(parent)
            {
                NotifyFilter = filters,
                IncludeSubdirectories = recursive,
            };
            foreach (var name in names) watcher.Filters.Add(Path.GetFileName(name));
            watcher.Created += OnEntryChange;
            watcher.Deleted += OnEntryChange;
            watcher.Renamed += OnEntryChange;
            watcher.Changed += OnEntryChange;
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

        void OnEntryChange(object sender, FileSystemEventArgs args)
        {
            if (!Matches(args.Name) && !(args is RenamedEventArgs rename && Matches(rename.OldName))) return;
            if (args.ChangeType == WatcherChangeTypes.Changed && !File.Exists(args.FullPath)) return;
            lock (_lock)
            {
                if (location.Parent == watcher || location.Recovery.Contains((FileSystemWatcher)sender))
                    QueueLocationChange(location);
            }
        }

        bool Matches(string? entry)
        {
            foreach (var name in names)
            {
                if (string.Equals(name, entry, PathComparison)) return true;
            }
            return false;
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
                else if (!location.Recovery.Remove(failed)) return;
                failed.Dispose();
            }
            if (location.Pending) return;
            location.Pending = true;
        }
        _ = RefreshLocationAsync(location);
    }
}
