using System.IO.Enumeration;
using System.Text.RegularExpressions;
using ExpressThat.LovelyGit.Services.Git.WorkingTree.Models;

namespace ExpressThat.LovelyGit.Services.Git.WorkingTree;

internal sealed partial class WorkingTreeStatusListService
{
    private static readonly EnumerationOptions AllEntries = new()
    {
        AttributesToSkip = 0,
        IgnoreInaccessible = false,
    };

    private async Task<UntrackedFileScanResult> FindUntrackedFilesAsync(
        string workTreeDirectory,
        string gitDirectory,
        HashSet<string> tracked,
        CancellationToken cancellationToken)
    {
        try
        {
            var matcher = await GitIgnoreMatcher
                .LoadAsync(workTreeDirectory, gitDirectory, cancellationToken)
                .ConfigureAwait(false);
            var files = new List<WorkingTreeChangedFile>();
            var pending = new Stack<(string Relative, GitIgnoreMatcher Rules)>();
            pending.Push((string.Empty, matcher));
            var visited = 0;
            while (pending.TryPop(out var current))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (++visited > _maxNativeUntrackedDirectories) return Incomplete;
                var root = current.Relative.Length == 0;
                var directory = root ? workTreeDirectory : Path.Combine(workTreeDirectory, current.Relative);
                var rules = root ? matcher : await current.Rules
                    .ForDirectoryAsync(directory, current.Relative, cancellationToken)
                    .ConfigureAwait(false);
                foreach (var entry in Entries(directory, current.Relative))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    // Git decides whether a nested marker belongs to a repository or worktree.
                    if (entry.IsGitMarker)
                    {
                        if (!root) return Incomplete;
                        continue;
                    }

                    if (entry.IsLink) return Incomplete;
                    if (entry.IsDirectory)
                    {
                        if (rules.IsIgnoredEntry(entry.Path, true)) continue;
                        if (visited + pending.Count >= _maxNativeUntrackedDirectories) return Incomplete;
                        pending.Push((entry.Path, rules));
                        continue;
                    }

                    if (tracked.Contains(entry.Path) || rules.IsIgnoredEntry(entry.Path, false)) continue;
                    // Only an extra eligible file proves overflow, even in the last directory.
                    if (files.Count == MaxNativeUntrackedFiles) return Incomplete;
                    files.Add(Create(entry.Path, null, "Added", WorkingTreeChangeGroup.Untracked));
                }
            }

            return new UntrackedFileScanResult(files, IsComplete: true);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException
            or RegexParseException or RegexMatchTimeoutException)
        {
            // A failed traversal cannot establish a clean checkout. Use the porcelain path.
            cancellationToken.ThrowIfCancellationRequested();
            return Incomplete;
        }
    }

    private static FileSystemEnumerable<WorkTreeEntry> Entries(string directory, string parent) =>
        new(directory, (ref FileSystemEntry entry) =>
        {
            var name = entry.FileName;
            var relative = parent.Length == 0 ? name.ToString() : string.Concat(parent, "/", name);
            return new WorkTreeEntry(
                relative,
                name.Equals(".git", StringComparison.OrdinalIgnoreCase),
                entry.IsDirectory,
                (entry.Attributes & FileAttributes.ReparsePoint) != 0);
        }, AllEntries);

    private readonly record struct WorkTreeEntry(string Path, bool IsGitMarker, bool IsDirectory, bool IsLink);

    private static UntrackedFileScanResult Incomplete => new([], IsComplete: false);

    private readonly record struct UntrackedFileScanResult(
        List<WorkingTreeChangedFile> Files,
        bool IsComplete);
}
