namespace ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Worktrees;

internal static class GitWorktreeReader
{
    private const int MaximumConcurrentReads = 32;

    public static async Task<IReadOnlyList<GitWorktree>> ReadAsync(
        string gitDirectory,
        string currentWorkTreeDirectory,
        CancellationToken cancellationToken)
    {
        var commonGitDirectory = await GitDirectoryPointer.ReadCommonAsync(gitDirectory, cancellationToken)
            .ConfigureAwait(false);
        return await ReadAsync(new GitRepositoryPaths(commonGitDirectory, gitDirectory, currentWorkTreeDirectory),
            cancellationToken).ConfigureAwait(false);
    }

    public static async Task<IReadOnlyList<GitWorktree>> ReadAsync(
        GitRepositoryPaths paths, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var gitDirectory = paths.WorktreeGitDirectory;
        var commonGitDirectory = paths.GitDirectory;
        var currentPath = NormalizePath(paths.WorkTreeDirectory);
        var isMain = commonGitDirectory.Equals(gitDirectory, PrimaryWorktreePath.PathComparison);
        var currentAdmin = isMain ? null : NormalizePath(gitDirectory);
        var worktrees = new List<GitWorktree>
        {
            ReadWorktree(
                gitDirectory,
                currentPath,
                isCurrent: true,
                isMain,
                cancellationToken),
        };

        var main = isMain ? null : await PrimaryWorktreePath.FindAsync(
            commonGitDirectory, currentPath, cancellationToken).ConfigureAwait(false);
        if (main != null)
            worktrees.Add(ReadWorktree(commonGitDirectory, main, false, true, cancellationToken));

        var worktreesDirectory = Path.Combine(commonGitDirectory, "worktrees");
        if (Directory.Exists(worktreesDirectory))
        {
            var adminDirectories = ListRegistrations(worktreesDirectory);
            worktrees.EnsureCapacity(worktrees.Count + adminDirectories.Length);
            if (adminDirectories.Length < 4)
            {
                foreach (var adminDirectory in adminDirectories)
                {
                    var linked = ReadLinkedWorktree(
                        adminDirectory, currentAdmin, currentPath, main, cancellationToken);
                    if (linked != null)
                    {
                        worktrees.Add(linked);
                    }
                }
            }
            else
            {
                var linked = new GitWorktree?[adminDirectories.Length];
                await Parallel.ForAsync(
                    0,
                    adminDirectories.Length,
                    new ParallelOptions
                    {
                        CancellationToken = cancellationToken,
                        MaxDegreeOfParallelism = MaximumConcurrentReads,
                    },
                    (index, token) =>
                    {
                        linked[index] = ReadLinkedWorktree(
                            adminDirectories[index], currentAdmin, currentPath, main, token);
                        return ValueTask.CompletedTask;
                    }).ConfigureAwait(false);
                foreach (var worktree in linked)
                {
                    if (worktree != null)
                    {
                        worktrees.Add(worktree);
                    }
                }
            }
        }

        worktrees.Sort(static (left, right) =>
        {
            var currentOrder = right.IsCurrent.CompareTo(left.IsCurrent);
            if (currentOrder != 0) return currentOrder;
            var mainOrder = right.IsMain.CompareTo(left.IsMain);
            if (mainOrder != 0) return mainOrder;
            var order = StringComparer.OrdinalIgnoreCase.Compare(left.Path, right.Path);
            return order != 0 ? order : StringComparer.Ordinal.Compare(left.Path, right.Path);
        });
        // Adjacent registrations with the same path have no unique command
        // target. Keep the path reserved, but never pick one by directory order.
        for (var i = 1; i < worktrees.Count; i++)
        {
            if (!worktrees[i - 1].Path.Equals(worktrees[i].Path, PrimaryWorktreePath.PathComparison)) continue;
            const string reason = "Multiple worktree registrations point to this folder. Repair the links and refresh.";
            worktrees[i - 1] = worktrees[i - 1] with { UnavailableReason = reason };
            worktrees[i] = worktrees[i] with { UnavailableReason = reason };
        }
        cancellationToken.ThrowIfCancellationRequested();
        return worktrees;
    }

    private static string[] ListRegistrations(string directory)
    {
        try
        {
            return Directory.GetDirectories(directory);
        }
        catch (DirectoryNotFoundException)
        {
            // Git removes the registry along with the last linked checkout.
            return [];
        }
    }

    private static GitWorktree? ReadLinkedWorktree(
        string adminDirectory,
        string? currentAdmin,
        string currentWorkTreeDirectory,
        string? main,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        // A manually moved checkout can still have a backlink to its former path.
        if (adminDirectory.Equals(currentAdmin, PrimaryWorktreePath.PathComparison)) return null;
        var worktreePath = GitWorktreeMetadata.ReadBacklink(adminDirectory, cancellationToken);
        if (worktreePath == null) return null;
        if (worktreePath.Equals(currentWorkTreeDirectory, PrimaryWorktreePath.PathComparison) ||
            worktreePath.Equals(main, PrimaryWorktreePath.PathComparison))
        {
            return null;
        }

        return ReadWorktree(
            adminDirectory,
            worktreePath,
            isCurrent: false,
            isMain: false,
            cancellationToken);
    }

    private static GitWorktree ReadWorktree(
        string gitDirectory,
        string worktreePath,
        bool isCurrent,
        bool isMain,
        CancellationToken cancellationToken)
    {
        var head = GitWorktreeMetadata.ReadHead(gitDirectory, isCurrent, cancellationToken);
        var unavailable = !isCurrent && !RepositoryRootCheck.IsValidSymbolicHead(head) &&
            !GitObjectId.TryParse(head, out _);
        const string HeadPrefix = "ref: refs/heads/";
        var branchName = head.StartsWith(HeadPrefix, StringComparison.Ordinal)
            ? head[HeadPrefix.Length..]
            : null;
        var lockReason = GitWorktreeMetadata.ReadLock(gitDirectory, cancellationToken);

        return new GitWorktree(
            worktreePath,
            branchName,
            isCurrent,
            lockReason != null,
            lockReason ?? string.Empty)
        {
            AdminDirectory = gitDirectory,
            IsMain = isMain,
            Head = head,
            UnavailableReason = unavailable
                ? "The worktree HEAD is missing, invalid or unreadable. Check the worktree and refresh."
                : null,
        };
    }

    private static string NormalizePath(string path) =>
        Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
}
