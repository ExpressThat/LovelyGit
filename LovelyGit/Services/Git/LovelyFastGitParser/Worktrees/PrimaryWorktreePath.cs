namespace ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Worktrees;

internal static class PrimaryWorktreePath
{
    // A separate git directory, bare repository or submodule's metadata can
    // live under an unrelated folder. Only infer a conventional checkout.
    public static async Task<string?> FindAsync(
        string commonDirectory,
        string currentPath,
        CancellationToken cancellationToken)
    {
        var git = Path.TrimEndingDirectorySeparator(Path.GetFullPath(commonDirectory));
        var parent = Path.GetDirectoryName(git);
        if (parent == null || !Path.GetFileName(git).Equals(".git", PathComparison) ||
            parent.Equals(currentPath, PathComparison) ||
            !File.Exists(Path.Combine(git, "HEAD")))
        {
            return null;
        }

        var layout = new Layout();
        foreach (var name in new[] { "config", "config.worktree" })
        {
            var path = Path.Combine(git, name);
            if (!File.Exists(path)) continue;
            layout.InCore = false;
            await PooledTextLineReader.ReadAsync(
                path, layout, static (line, state) => state.Observe(line), cancellationToken)
                .ConfigureAwait(false);
        }

        return layout.Bare || layout.CustomWorktree ? null : parent;
    }

    internal static StringComparison PathComparison => OperatingSystem.IsWindows()
        ? StringComparison.OrdinalIgnoreCase
        : StringComparison.Ordinal;

    private sealed class Layout
    {
        public bool InCore { get; set; }
        public bool Bare { get; private set; }
        public bool CustomWorktree { get; private set; }

        public void Observe(ReadOnlySpan<char> raw)
        {
            var line = raw.Trim();
            if (line.IsEmpty || line[0] is '#' or ';') return;
            if (line[0] == '[')
            {
                var end = line.IndexOf(']');
                InCore = end > 0 && line[1..end].Trim().Equals("core", StringComparison.OrdinalIgnoreCase);
                return;
            }
            if (!InCore) return;

            var comment = line.IndexOfAny('#', ';');
            if (comment >= 0) line = line[..comment].TrimEnd();
            var equals = line.IndexOf('=');
            var key = equals < 0 ? line : line[..equals].TrimEnd();
            if (key.Equals("worktree", StringComparison.OrdinalIgnoreCase)) CustomWorktree = true;
            if (!key.Equals("bare", StringComparison.OrdinalIgnoreCase)) return;
            var value = equals < 0 ? "true".AsSpan() : line[(equals + 1)..].Trim().Trim('"');
            Bare = !value.IsEmpty && !value.Equals("false", StringComparison.OrdinalIgnoreCase)
                && !value.Equals("no", StringComparison.OrdinalIgnoreCase)
                && !value.Equals("off", StringComparison.OrdinalIgnoreCase)
                && !value.SequenceEqual("0");
        }
    }
}
