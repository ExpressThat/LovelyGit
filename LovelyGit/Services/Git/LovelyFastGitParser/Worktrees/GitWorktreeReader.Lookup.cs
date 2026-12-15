namespace ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Worktrees;

internal static partial class GitWorktreeReader
{
    private const string AmbiguousPath =
        "Multiple worktree registrations point to this folder. Repair the links and refresh.";

    // Commands need one checkout. Scan every backlink to rule out ambiguity, but
    // only read HEAD and lock metadata for the requested folder. Never cache a match.
    internal static async Task<GitWorktree?> FindAsync(
        GitRepositoryPaths paths, string target, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var current = NormalizePath(paths.WorkTreeDirectory);
        var admin = NormalizePath(paths.WorktreeGitDirectory);
        var comparison = PrimaryWorktreePath.PathComparison;
        var isMain = paths.GitDirectory.Equals(paths.WorktreeGitDirectory, comparison);
        if (target.Equals(current, comparison))
            return ReadWorktree(admin, current, true, isMain, token);

        if (!isMain)
        {
            var primary = await PrimaryWorktreePath.FindAsync(paths.GitDirectory, current, token)
                .ConfigureAwait(false);
            if (primary != null && target.Equals(primary, comparison))
                return ReadWorktree(paths.GitDirectory, primary, false, true, token);
        }

        var registry = Path.Combine(paths.GitDirectory, "worktrees");
        if (!Directory.Exists(registry)) return null;
        var directories = ListRegistrations(registry);
        string? match = null;
        string? registeredPath = null;
        var ambiguous = false;
        if (directories.Length < 4)
        {
            foreach (var directory in directories) Check(directory, token);
        }
        else
        {
            await Parallel.ForAsync(0, directories.Length, new ParallelOptions
            {
                CancellationToken = token,
                MaxDegreeOfParallelism = MaximumConcurrentReads,
            }, (index, ct) =>
            {
                Check(directories[index], ct);
                return ValueTask.CompletedTask;
            }).ConfigureAwait(false);
        }

        token.ThrowIfCancellationRequested();
        if (ambiguous) throw new InvalidOperationException(AmbiguousPath);
        return match != null && registeredPath != null
            ? ReadWorktree(match, registeredPath, false, false, token)
            : null;

        void Check(string directory, CancellationToken ct)
        {
            if (!isMain && directory.Equals(admin, comparison)) return;
            var path = GitWorktreeMetadata.ReadBacklink(directory, ct);
            if (path == null || !target.Equals(path, comparison)) return;
            if (Interlocked.CompareExchange(ref match, directory, null) != null)
                Volatile.Write(ref ambiguous, true);
            else
                registeredPath = path;
        }
    }
}
