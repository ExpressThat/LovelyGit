using System.Text;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

namespace ExpressThat.LovelyGit.Services.Git.WorkingTree;

internal sealed class GitIgnoreService(GitCliService git)
{
    public GitIgnoreService() : this(new GitCliService()) { }

    // A slow disk must not stall unrelated repositories. Linked worktrees
    // share info/exclude even though their checkout reservations differ.
    private readonly Dictionary<string, TaskCompletionSource> _writes = new(StringComparer.OrdinalIgnoreCase);

    public async Task<(GitIgnoreResult Result, GitRepositoryPaths Paths)> AddExactPathAsync(
        ResolveSavedCheckout resolve,
        string relativePath,
        GitIgnoreTarget target,
        CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(target)) throw new ArgumentOutOfRangeException(nameof(target));
        var normalized = NormalizeRepositoryPath(relativePath);
        var pattern = BuildExactPattern(normalized);
        cancellationToken.ThrowIfCancellationRequested();
        var paths = await resolve(cancellationToken).ConfigureAwait(false);

        var file = new GitIgnoreFile(paths, target, git);
        var owner = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        while (true)
        {
            Task previous;
            lock (_writes)
            {
                if (_writes.TryAdd(file.Destination, owner)) break;
                previous = _writes[file.Destination].Task;
            }
            await previous.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        try
        {
            await resolve.RecheckAsync(paths, cancellationToken).ConfigureAwait(false);
            var added = await file.AddAsync(resolve, normalized, pattern, cancellationToken).ConfigureAwait(false);
            if (added) await resolve.RecheckAfterGitAsync(paths).ConfigureAwait(false);
            else await resolve.RecheckAsync(paths, cancellationToken).ConfigureAwait(false);
            return (new GitIgnoreResult
            {
                Added = added,
                Pattern = pattern,
                Target = target,
            }, paths);
        }
        finally
        {
            lock (_writes) _writes.Remove(file.Destination);
            owner.SetResult();
        }
    }

    internal static string BuildExactPattern(string relativePath)
    {
        var builder = new StringBuilder(relativePath.Length + 1).Append('/');
        foreach (var character in relativePath)
        {
            if (character is '*' or '?' or '[' or ']' or '\\' or ' ')
            {
                builder.Append('\\');
            }

            builder.Append(character);
        }

        return builder.ToString();
    }

    private static string NormalizeRepositoryPath(string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath) ||
            relativePath.ContainsAny(['\r', '\n', '\0']) ||
            Path.IsPathRooted(relativePath))
        {
            throw new ArgumentException("A repository-relative path is required.", nameof(relativePath));
        }

        var normalized = Path.DirectorySeparatorChar == '\\' ? relativePath.Replace('\\', '/') : relativePath;
        var comparison = OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        var path = normalized.EndsWith('/') ? normalized.AsSpan(..^1) : normalized.AsSpan();
        foreach (var range in path.Split('/'))
        {
            var part = path[range];
            if (part.IsEmpty || part is "." or ".." ||
                (OperatingSystem.IsWindows() && (part.Contains(':') || part[^1] is ' ' or '.')))
                throw new ArgumentException("The ignored path must stay inside the repository.", nameof(relativePath));
            if (part.Equals(".git", comparison))
                throw new ArgumentException("Git metadata cannot be ignored.", nameof(relativePath));
        }
        return normalized;
    }
}
