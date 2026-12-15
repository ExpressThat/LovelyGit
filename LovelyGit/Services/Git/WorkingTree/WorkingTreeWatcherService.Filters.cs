using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.WorkingTree.Models;

namespace ExpressThat.LovelyGit.Services.Git.WorkingTree;

internal sealed partial class WorkingTreeWatcherService : IDisposable
{
    private void AddWatcher(string path, string filter, bool includeSubdirectories)
    {
        if (!Directory.Exists(path))
        {
            return;
        }

        var watcher = new FileSystemWatcher(path, filter)
        {
            IncludeSubdirectories = includeSubdirectories,
            NotifyFilter = NotifyFilters.FileName
                | NotifyFilters.DirectoryName
                | NotifyFilters.LastWrite
                | NotifyFilters.Size
                | NotifyFilters.CreationTime,
        };
        watcher.Changed += OnFileChanged;
        watcher.Created += OnFileChanged;
        watcher.Deleted += OnFileChanged;
        watcher.Renamed += OnFileChanged;
        watcher.Error += OnWatcherError;
        try
        {
            watcher.EnableRaisingEvents = true;
            _watchers.Add(watcher);
        }
        catch
        {
            watcher.Dispose();
            throw;
        }
    }

    private void AddWorkTreeWatchers(IReadOnlyList<WorkTreeWatchRoot> watchRoots)
    {
        foreach (var watchRoot in watchRoots)
        {
            if (_watchedWorkTreePaths.Add(watchRoot.Path))
            {
                AddWatcher(watchRoot.Path, "*", watchRoot.IncludeSubdirectories);
            }
        }
    }

    private void OnFileChanged(object sender, FileSystemEventArgs eventArgs)
    {
        if (HandleMetadata(sender, eventArgs)) return;
        if (eventArgs is RenamedEventArgs || Path.GetFileName(eventArgs.FullPath.AsSpan()).Equals(".git", PathComparison))
        {
            lock (_lock) ForgetParentCore();
        }
        var handling = ClassifyWorkTreePath(eventArgs.FullPath);
        if (eventArgs is RenamedEventArgs renamed && ClassifyWorkTreePath(renamed.OldFullPath) != handling)
            handling = PathHandling.Refresh;
        if (handling == PathHandling.Ignore) return;

        if (!OperatingSystem.IsWindows()) TryAddCreatedWorkTreeDirectoryWatcher(sender, eventArgs.FullPath);
        QueueInvalidation(handling == PathHandling.Observe ? CreateObservedChange(eventArgs) : null, sender);
    }

    // On Windows a second handle to a child directory blocks renaming the
    // checkout. The recursive root watch already receives these events.
    private static bool IncludesGitDirectory(GitRepositoryPaths paths)
    {
        if (!OperatingSystem.IsWindows() ||
            !string.Equals(paths.GitDirectory, Path.Combine(paths.WorkTreeDirectory, ".git"),
                StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }
        return (new DirectoryInfo(paths.GitDirectory).Attributes & FileAttributes.ReparsePoint) == 0;
    }

    private void TryAddCreatedWorkTreeDirectoryWatcher(object sender, string path)
    {
        string? workTreeDirectory;
        lock (_lock)
        {
            workTreeDirectory = _activeWorkTreeDirectory;
        }

        if (string.IsNullOrEmpty(workTreeDirectory)
            || !Directory.Exists(path)
            || Path.GetDirectoryName(path) is not { } parent
            || !string.Equals(parent, workTreeDirectory, StringComparison.OrdinalIgnoreCase)
            || !ShouldWatchAsWorkTreeRoot(path))
        {
            return;
        }

        lock (_lock)
        {
            if (_disposed || sender is not FileSystemWatcher source ||
                !_watchers.Contains(source) || !_watchedWorkTreePaths.Add(path))
            {
                return;
            }

            AddWatcher(path, "*", includeSubdirectories: true);
        }
    }

    private WorkingTreeChangedFile? CreateObservedChange(FileSystemEventArgs eventArgs)
    {
        string? workTreeDirectory;
        lock (_lock)
        {
            workTreeDirectory = _activeWorkTreeDirectory;
        }

        if (string.IsNullOrEmpty(workTreeDirectory))
        {
            return null;
        }

        var path = NormalizeObservedPath(workTreeDirectory, eventArgs.FullPath);
        if (path == null || Directory.Exists(eventArgs.FullPath))
        {
            return null;
        }

        var oldPath = eventArgs is RenamedEventArgs renamed
            ? NormalizeObservedPath(workTreeDirectory, renamed.OldFullPath)
            : null;
        var status = ToObservedStatus(eventArgs.ChangeType);
        return new WorkingTreeChangedFile
        {
            Path = path,
            OldPath = oldPath,
            Status = status,
            Group = status == "Added"
                ? WorkingTreeChangeGroup.Untracked
                : WorkingTreeChangeGroup.Unstaged,
        };
    }

    private static string? NormalizeObservedPath(string workTreeDirectory, string path)
    {
        var relativePath = Path.GetRelativePath(workTreeDirectory, path).Replace('\\', '/');
        if (relativePath.Equals("..", StringComparison.Ordinal)
            || relativePath.StartsWith("../", StringComparison.Ordinal)
            || relativePath.Equals(".git", StringComparison.Ordinal)
            || relativePath.StartsWith(".git/", StringComparison.Ordinal))
        {
            return null;
        }

        return relativePath;
    }

    private static string ToObservedStatus(WatcherChangeTypes changeType) =>
        changeType switch
        {
            WatcherChangeTypes.Created or WatcherChangeTypes.Renamed => "Added",
            WatcherChangeTypes.Deleted => "Deleted",
            _ => "Modified",
        };

}
