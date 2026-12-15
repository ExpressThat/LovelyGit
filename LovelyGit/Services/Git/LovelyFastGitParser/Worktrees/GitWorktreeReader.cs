using System.Text;

namespace ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Worktrees;

internal static class GitWorktreeReader
{
    private const int MaximumConcurrentReads = 32;

    public static async Task<IReadOnlyList<GitWorktree>> ReadAsync(
        string gitDirectory,
        string currentWorkTreeDirectory,
        CancellationToken cancellationToken)
    {
        var commonGitDirectory = await ResolveCommonGitDirectoryAsync(gitDirectory, cancellationToken)
            .ConfigureAwait(false);
        var currentPath = NormalizePath(currentWorkTreeDirectory);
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
            var adminDirectories = Directory.GetDirectories(worktreesDirectory);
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
            return mainOrder != 0 ? mainOrder : StringComparer.OrdinalIgnoreCase.Compare(left.Path, right.Path);
        });
        return worktrees;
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
        var rawWorktreePath = ReadWorktreePath(adminDirectory, cancellationToken);
        if (string.IsNullOrWhiteSpace(rawWorktreePath))
        {
            return null;
        }
        var worktreePath = NormalizePath(rawWorktreePath);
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
        var head = ReadTrimmed(Path.Combine(gitDirectory, "HEAD"), cancellationToken);
        const string HeadPrefix = "ref: refs/heads/";
        var branchName = head.StartsWith(HeadPrefix, StringComparison.Ordinal)
            ? head[HeadPrefix.Length..]
            : null;
        var lockPath = Path.Combine(gitDirectory, "locked");
        var isLocked = File.Exists(lockPath);
        var lockReason = isLocked
            ? ReadExistingTrimmed(lockPath, cancellationToken)
            : string.Empty;

        return new GitWorktree(
            worktreePath,
            branchName,
            isCurrent,
            isLocked,
            lockReason)
        {
            AdminDirectory = gitDirectory,
            IsMain = isMain,
            Head = head,
        };
    }

    private static async Task<string> ResolveCommonGitDirectoryAsync(
        string gitDirectory,
        CancellationToken cancellationToken)
    {
        var commonDirPath = Path.Combine(gitDirectory, "commondir");
        if (!File.Exists(commonDirPath))
        {
            return gitDirectory;
        }

        var text = (await File.ReadAllTextAsync(commonDirPath, cancellationToken).ConfigureAwait(false))
            .Trim();
        return Path.GetFullPath(Path.IsPathRooted(text) ? text : Path.Combine(gitDirectory, text));
    }

    private static string ReadWorktreePath(
        string adminDirectory,
        CancellationToken cancellationToken)
    {
        var gitDirPath = Path.Combine(adminDirectory, "gitdir");
        if (!File.Exists(gitDirPath)) return string.Empty;
        return ReadExistingTrimmed(gitDirPath, cancellationToken, adminDirectory);
    }

    private static string ResolveBacklink(ReadOnlySpan<char> gitFilePath, string adminDirectory)
    {
        if (gitFilePath.Length == 0) return string.Empty;
        // Git's relative worktree links are relative to the file containing
        // each pointer, in both directions.
        if (Path.IsPathFullyQualified(gitFilePath))
            return Path.GetDirectoryName(gitFilePath).ToString();
        var resolved = Path.GetFullPath(gitFilePath.ToString(), Path.GetFullPath(adminDirectory));
        return Path.GetDirectoryName(resolved) ?? string.Empty;
    }

    private static string ReadTrimmed(string path, CancellationToken cancellationToken)
    {
        if (!File.Exists(path)) return string.Empty;
        return ReadExistingTrimmed(path, cancellationToken);
    }

    private static string ReadExistingTrimmed(
        string path,
        CancellationToken cancellationToken,
        string? backlinkDirectory = null)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Span<byte> buffer = stackalloc byte[4 * 1024];
        using var handle = File.OpenHandle(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete,
            FileOptions.SequentialScan);
        var length = RandomAccess.Read(handle, buffer, 0);
        Span<byte> overflow = stackalloc byte[1];
        if (length == buffer.Length && RandomAccess.Read(handle, overflow, length) != 0)
        {
            var text = File.ReadAllText(path).Trim();
            cancellationToken.ThrowIfCancellationRequested();
            return backlinkDirectory == null ? text : ResolveBacklink(text, backlinkDirectory);
        }
        var bytes = TrimUtf8(buffer[..length]);
        if (backlinkDirectory == null) return Encoding.UTF8.GetString(bytes);
        // Only the parent directory survives an absolute .git backlink.
        Span<char> chars = stackalloc char[bytes.Length];
        var written = Encoding.UTF8.GetChars(bytes, chars);
        return ResolveBacklink(chars[..written], backlinkDirectory);
    }

    private static ReadOnlySpan<byte> TrimUtf8(ReadOnlySpan<byte> value)
    {
        if (value.Length >= 3 && value[0] == 0xef && value[1] == 0xbb && value[2] == 0xbf)
        {
            value = value[3..];
        }
        var start = 0;
        while (start < value.Length && IsAsciiWhitespace(value[start])) start++;
        var end = value.Length;
        while (end > start && IsAsciiWhitespace(value[end - 1])) end--;
        return value[start..end];
    }

    private static bool IsAsciiWhitespace(byte value) =>
        value is (byte)' ' or (byte)'\t' or (byte)'\r' or (byte)'\n' or 0x0b or 0x0c;

    private static string NormalizePath(string path) =>
        Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
}
