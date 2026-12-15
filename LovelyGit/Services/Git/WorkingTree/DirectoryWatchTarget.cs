namespace ExpressThat.LovelyGit.Services.Git.WorkingTree;

internal readonly record struct DirectoryWatchTarget(string Parent, string Name, bool IsAncestor)
{
    internal static DirectoryWatchTarget? Find(string directory, Func<string, bool> exists)
    {
        if (!Path.IsPathFullyQualified(directory)) return null;
        var child = Path.TrimEndingDirectorySeparator(directory);
        if (Path.GetDirectoryName(child) is not { } parent) return null;
        if (exists(parent)) return new(parent, Path.GetFileName(child), false);

        // A disconnected drive or share can take seconds per filesystem call.
        // Probe its root before walking any of the intervening path components.
        var root = Path.GetPathRoot(parent)!;
        if (parent.Length == root.Length || !exists(root)) return null;

        // Narrow the interval between the last known accessible directory
        // and the first known missing one, splitting only at path separators.
        var accessible = root;
        var missingEnd = parent.Length;
        while (true)
        {
            var start = accessible.Length + (Path.EndsInDirectorySeparator(accessible) ? 0 : 1);
            var remaining = parent.AsSpan(start, missingEnd - start);
            var midpoint = remaining.Length / 2;
            var next = remaining[midpoint..].IndexOf(Path.DirectorySeparatorChar);
            var split = next >= 0 ? midpoint + next : remaining[..midpoint].LastIndexOf(Path.DirectorySeparatorChar);
            if (split < 0) return new(accessible, remaining.ToString(), true);

            var candidate = parent[..(start + split)];
            if (exists(candidate)) accessible = candidate;
            else missingEnd = candidate.Length;
        }
    }
}
