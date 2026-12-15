using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Worktrees;

namespace ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

internal static class RepositoryRootCheck
{
    public static async Task<string?> GetErrorAsync(string? path) =>
        (await InspectAsync(path).ConfigureAwait(false)).Error;

    internal static async ValueTask<(string? Error, GitRepositoryPaths? Paths)> InspectAsync(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path) || !Directory.Exists(path))
        {
            return ("LovelyGit can’t reach the saved folder. It may have moved, or its drive may be disconnected.", null);
        }

        try
        {
            // Do not walk upwards. A missing nested repository must not resolve to its parent.
            if (Path.GetFileName(Path.TrimEndingDirectorySeparator(path)).Equals(".git", StringComparison.OrdinalIgnoreCase))
            {
                return ("Choose the repository folder that contains .git.", null);
            }
            var paths = await GitRepositoryDiscovery.ResolveRepositoryPathsAsync(path, CancellationToken.None)
                .ConfigureAwait(false);
            const string missing = "Git metadata is missing or inaccessible. Check the worktree and its main repository.";
            if (!Directory.Exists(Path.Combine(paths.GitDirectory, "objects"))) return (missing, null);
            if (await ReadValidHeadAsync(paths).ConfigureAwait(false) != null) return (null, paths);
            var message = File.Exists(Path.Combine(paths.WorktreeGitDirectory, "HEAD"))
                ? "The selected repository has an invalid HEAD. Check its Git metadata and try again."
                : missing;
            return (message, null);
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException
                                      or ArgumentException or NotSupportedException)
        {
            return ("LovelyGit can’t read the Git metadata in this folder. Check its .git entry and permissions.", null);
        }
    }

    // An unborn branch needs no target yet. A detached ID must match the
    // common repository's object format, including for linked worktrees.
    internal static async ValueTask<string?> ReadValidHeadAsync(GitRepositoryPaths paths, string? previous = null)
    {
        string value;
        try
        {
            value = GitWorktreeMetadata.ReadHead(paths.WorktreeGitDirectory, current: true, CancellationToken.None);
        }
        catch (Exception error) when (error is InvalidDataException or System.Text.DecoderFallbackException)
        {
            return null;
        }
        if (value == previous) return previous;
        if (IsValidSymbolicHead(value)) return value;
        if (!GitObjectId.TryParse(value, out var detached)) return null;

        var format = await GitRepositoryDiscovery.ReadObjectFormatAsync(paths.GitDirectory, CancellationToken.None)
            .ConfigureAwait(false);
        return detached.ObjectFormat == format ? value : null;
    }

    internal static bool IsValidSymbolicHead(ReadOnlySpan<char> value) =>
        value.StartsWith("ref: ") && IsValidRefName(value["ref: ".Length..]);

    internal static bool IsValidRefName(ReadOnlySpan<char> value)
    {
        if (!value.StartsWith("refs/") || value[^1] == '.' ||
            value.Contains("..", StringComparison.Ordinal) ||
            value.Contains("@{", StringComparison.Ordinal)) return false;

        var name = value["refs/".Length..];
        foreach (var c in name)
        {
            if (c <= ' ' || c == 127 || c is '~' or '^' or ':' or '?' or '*' or '[' or '\\')
                return false;
        }
        foreach (var range in name.Split('/'))
        {
            var part = name[range];
            if (part.IsEmpty || part[0] == '.' || part.EndsWith(".lock")) return false;
        }
        return !name.IsEmpty;
    }
}
