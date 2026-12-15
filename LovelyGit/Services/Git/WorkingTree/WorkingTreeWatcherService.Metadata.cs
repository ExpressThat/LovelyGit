using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

namespace ExpressThat.LovelyGit.Services.Git.WorkingTree;

internal sealed partial class WorkingTreeWatcherService
{
    [Flags]
    internal enum MetadataChange
    {
        None = 0,
        Index = 1,
        Head = 2,
        Refs = 4,
        Location = 8,
        IgnoreRules = 16,
        WorkTree = 32,
        HeadRemoved = 64,
        Worktrees = 128,
        Config = 256,
    }

    private static readonly StringComparison PathComparison = OperatingSystem.IsWindows()
        ? StringComparison.OrdinalIgnoreCase
        : StringComparison.Ordinal;

    internal sealed class MetadataPaths(GitRepositoryPaths paths)
    {
        public GitRepositoryPaths Paths { get; } = paths;
        private readonly string _marker = Path.Combine(paths.WorkTreeDirectory, ".git");
        private readonly string _common = Path.TrimEndingDirectorySeparator(paths.GitDirectory) + Path.DirectorySeparatorChar;
        private readonly string _admin = Path.TrimEndingDirectorySeparator(paths.WorktreeGitDirectory) + Path.DirectorySeparatorChar;

        public MetadataChange Classify(string path, WatcherChangeTypes change)
        {
            if (path.Equals(_marker, PathComparison))
            {
                // A directory timestamp can change on every Git command. A file
                // here is a worktree pointer and can be rewritten in place.
                if (change == WatcherChangeTypes.Changed &&
                    _marker.Equals(Paths.WorktreeGitDirectory, PathComparison)) return MetadataChange.None;
                return MetadataChange.Location;
            }

            var inAdmin = path.StartsWith(_admin, PathComparison);
            if (inAdmin)
            {
                var relative = path.AsSpan(_admin.Length);
                if (relative.Equals("commondir", PathComparison)) return MetadataChange.Location;
                if (relative.Equals("HEAD", PathComparison))
                    return change == WatcherChangeTypes.Deleted ? MetadataChange.HeadRemoved : MetadataChange.Head;
                if (relative.Equals("index", PathComparison)) return MetadataChange.Index;
                if (relative.Equals("BISECT_HEAD", PathComparison) ||
                    relative.Equals("BISECT_START", PathComparison) ||
                    relative.Equals("BISECT_LOG", PathComparison)) return MetadataChange.Refs;
            }
            if (path.StartsWith(_common, PathComparison))
            {
                var relative = path.AsSpan(_common.Length);
                if (relative.Equals("config", PathComparison)) return MetadataChange.Config;
                if (relative.Equals("worktrees", PathComparison))
                {
                    if (change == WatcherChangeTypes.Changed) return MetadataChange.None;
                    // A separate Git directory needs a new recursive registry
                    // watch when the first linked checkout appears.
                    return _marker.Equals(Paths.GitDirectory, PathComparison) && OperatingSystem.IsWindows()
                        ? MetadataChange.Worktrees : MetadataChange.Location;
                }
                if (relative.StartsWith("worktrees/", PathComparison) ||
                    relative.StartsWith("worktrees\\", PathComparison))
                {
                    var entry = relative["worktrees/".Length..];
                    var separator = entry.IndexOfAny('/', '\\');
                    if (separator < 0)
                    {
                        if (change == WatcherChangeTypes.Changed) return MetadataChange.None;
                        return path.Equals(Paths.WorktreeGitDirectory, PathComparison)
                            ? MetadataChange.Location : MetadataChange.Worktrees;
                    }
                    var name = entry[(separator + 1)..];
                    return name.Equals("HEAD", PathComparison) || name.Equals("gitdir", PathComparison) ||
                        name.Equals("locked", PathComparison) ? MetadataChange.Worktrees : MetadataChange.None;
                }
                if (relative.Equals("objects", PathComparison) || relative.Equals("refs", PathComparison))
                    return change == WatcherChangeTypes.Changed ? MetadataChange.None : MetadataChange.Location;
                if (relative.Equals("info/exclude", PathComparison) ||
                    relative.Equals("info\\exclude", PathComparison)) return MetadataChange.IgnoreRules;
                if (relative.Equals("HEAD", PathComparison)) return MetadataChange.Refs;
                if (IsRef(relative)) return MetadataChange.Refs;
                return MetadataChange.None;
            }

            if (inAdmin) return MetadataChange.None;
            return Path.GetFileName(path.AsSpan()).SequenceEqual(".gitignore")
                ? MetadataChange.IgnoreRules : MetadataChange.WorkTree;
        }
    }

    private static bool IsRef(ReadOnlySpan<char> relative) =>
        relative.Equals("packed-refs", PathComparison) ||
        ((relative.StartsWith("refs/", PathComparison) || relative.StartsWith("refs\\", PathComparison)) &&
            !relative.EndsWith(".lock", PathComparison));

    private bool HandleMetadata(object sender, FileSystemEventArgs args)
    {
        MetadataPaths metadata;
        WatchedLocation location;
        lock (_lock)
        {
            if (_disposed || _metadata == null || _location == null ||
                sender is not FileSystemWatcher watcher || !_watchers.Contains(watcher)) return true;
            metadata = _metadata;
            location = _location;
        }

        var change = metadata.Classify(args.FullPath, args.ChangeType);
        if (args is RenamedEventArgs renamed)
            change |= metadata.Classify(renamed.OldFullPath, WatcherChangeTypes.Deleted);

        if ((change & MetadataChange.Location) != 0)
        {
            QueueLocationChange(location);
            return true;
        }
        if ((change & (MetadataChange.IgnoreRules | MetadataChange.Config)) != 0)
        {
            lock (_lock) ForgetParentCore();
            _ = RefreshIgnoreMatcherAsync(sender, (change & MetadataChange.Config) != 0);
        }
        if ((change & (MetadataChange.Head | MetadataChange.HeadRemoved |
                       MetadataChange.Refs | MetadataChange.Worktrees | MetadataChange.Config)) != 0)
            QueueGraphInvalidation(sender, change);
        change &= ~(MetadataChange.Worktrees | MetadataChange.Config);
        if (change == MetadataChange.WorkTree) return false;
        if (change is not (MetadataChange.None or MetadataChange.HeadRemoved))
        {
            var baselineChanged = (change & (MetadataChange.Head | MetadataChange.Index)) != 0;
            QueueInvalidation(source: sender, baselineChanged: baselineChanged);
        }
        return true;
    }
}
