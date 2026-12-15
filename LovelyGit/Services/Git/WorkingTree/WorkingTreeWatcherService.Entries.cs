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
                    + (_location?.Recovery.Count ?? 0);
            }
        }
    }

    private void EnsureParentWatch(WatchedLocation location, bool verifyParent = false)
    {
        if (!Path.IsPathFullyQualified(location.Path)) return;
        if (location.Parent is { } current)
        {
            if (!location.WatchingAncestor && (!verifyParent || Directory.Exists(current.Path))) return;
            location.Parent = null;
            current.Dispose();
        }

        location.Parent = WatchDirectoryEntry(location, location.Path, out var watchingAncestor);
        location.WatchingAncestor = watchingAncestor;
    }

    // When several levels are missing, follow just the next directory name.
    // Never install a recursive watcher on an unrelated ancestor or volume.
    private FileSystemWatcher? WatchDirectoryEntry(WatchedLocation location, string directory,
        out bool watchingAncestor)
    {
        var target = DirectoryWatchTarget.Find(directory, Directory.Exists);
        watchingAncestor = target?.IsAncestor == true;
        if (target is not { } entry) return null;
        var watcher = WatchEntry(location, entry.Parent, NotifyFilters.DirectoryName, false, entry.Name);
        // A restore can race the gap between inspecting and arming the parent.
        if (watcher != null && watchingAncestor && Directory.Exists(Path.Combine(entry.Parent, entry.Name)))
            QueueLocationChange(location);
        return watcher;
    }

    // During recovery, keep only the watches needed to notice the missing inputs.
    // Avoid a handle inside a normal checkout on Windows so it can still move.
    private void WatchForMetadata(WatchedLocation location, string? admin, string? common = null)
    {
        if (!Directory.Exists(location.Path))
        {
            if (location.Parent == null) WaitForVolume(location);
            else location.StopRecovery();
            return;
        }
        if (location.Recovery.Count != 0) return;
        var marker = Path.Combine(location.Path, ".git");
        if (Directory.Exists(marker))
        {
            Track(location.Path, true, ".git", Path.Combine(".git", "HEAD"),
                Path.Combine(".git", "objects"), Path.Combine(".git", "commondir"), Path.Combine(".git", "config"));
            if (common != null && !common.Equals(marker, PathComparison)) TrackExternal(common, "objects", "config");
            return;
        }

        Track(location.Path, false, ".git");
        if (admin == null || !File.Exists(marker)) return;
        if (admin.Equals(common, PathComparison))
            TrackExternal(admin, "HEAD", "commondir", "objects", "config");
        else
        {
            TrackExternal(admin, "HEAD", "commondir");
            if (common != null) TrackExternal(common, "objects", "config");
        }

        void TrackExternal(string directory, params string[] names)
        {
            if (Directory.Exists(directory)) Track(directory, false, names);
            else if (WatchDirectoryEntry(location, directory, out _) is { } watcher)
                location.Recovery.Add(watcher);
            else WaitForVolume(location);
        }

        void Track(string parent, bool recursive, params string[] names)
        {
            var filters = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite;
            var watcher = WatchEntry(location, parent, filters, recursive, names);
            if (watcher != null) location.Recovery.Add(watcher);
            else WaitForVolume(location);
        }
    }

    private FileSystemWatcher? WatchEntry(WatchedLocation location, string parent, NotifyFilters filters,
        bool recursive, params string[] names)
    {
        FileSystemWatcher? watcher = null;
        try
        {
            watcher = CreateEntryWatcher(parent);
            watcher.NotifyFilter = filters;
            watcher.IncludeSubdirectories = recursive;
            foreach (var name in names) watcher.Filters.Add(Path.GetFileName(name));
            watcher.Created += OnEntryChange;
            watcher.Deleted += OnEntryChange;
            watcher.Renamed += OnEntryChange;
            watcher.Changed += OnEntryChange;
            watcher.Error += (_, _) => QueueLocationChange(location, watcher);
            watcher.EnableRaisingEvents = true;
            return watcher;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException
                                      or NotSupportedException)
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
        Task pending;
        lock (_lock)
        {
            if (_disposed || _location != location) return;
            if (failed != null)
            {
                if (location.Parent == failed) location.Parent = null;
                else if (!location.Recovery.Remove(failed)) return;
                failed.Dispose();
            }
            if (location.Pending != null) return;
            pending = Task.Delay(WorkTreeDebounceDelay);
            location.Pending = pending;
        }
        _ = RefreshLocationAsync(location, pending);
    }
}
