namespace ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

internal static class RepositoryRootCheck
{
    public static async Task<string?> GetErrorAsync(string? path, bool validateHead = false)
    {
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path) || !Directory.Exists(path))
        {
            return "LovelyGit can’t reach the saved folder. It may have moved, or its drive may be disconnected.";
        }

        try
        {
            // Do not walk upwards. A missing nested repository must not resolve to its parent.
            if (Path.GetFileName(Path.TrimEndingDirectorySeparator(path)).Equals(".git", StringComparison.OrdinalIgnoreCase))
            {
                return "Choose the repository folder that contains .git.";
            }
            var paths = await GitRepositoryDiscovery.ResolveRepositoryPathsAsync(path, CancellationToken.None)
                .ConfigureAwait(false);
            if (!File.Exists(Path.Combine(paths.WorktreeGitDirectory, "HEAD")) ||
                !Directory.Exists(Path.Combine(paths.GitDirectory, "objects")))
            {
                return "Git metadata is missing or inaccessible. Check the worktree and its main repository.";
            }
            if (validateHead && !await HasValidHeadAsync(paths).ConfigureAwait(false))
            {
                return "The selected repository has an invalid HEAD. Check the folder before reconnecting.";
            }
            return null;
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException
                                      or ArgumentException or NotSupportedException)
        {
            return "LovelyGit can’t read the Git metadata in this folder. Check its .git entry and permissions.";
        }
    }

    private static async Task<bool> HasValidHeadAsync(GitRepositoryPaths paths)
    {
        var headPath = Path.Combine(paths.WorktreeGitDirectory, "HEAD");
        string value;
        using (var stream = new FileStream(headPath, FileMode.Open, FileAccess.Read,
                   FileShare.ReadWrite | FileShare.Delete, bufferSize: 1))
        {
            var length = stream.Length;
            if (length is 0 or > 4096) return false;
            Span<byte> buffer = stackalloc byte[4096];
            var bytes = buffer[..(int)length];
            stream.ReadExactly(bytes);
            value = System.Text.Encoding.UTF8.GetString(bytes).TrimEnd('\r', '\n');
        }

        if (value.StartsWith("ref: ", StringComparison.Ordinal))
            return IsValidSymbolicHead(value);

        var format = await GitRepositoryDiscovery.ReadObjectFormatAsync(paths.GitDirectory, CancellationToken.None)
            .ConfigureAwait(false);
        return GitObjectId.TryParse(value.AsSpan(), format, out _);
    }

    internal static bool IsValidSymbolicHead(ReadOnlySpan<char> value)
    {
        if (!value.StartsWith("ref: refs/") || value[^1] == '.' ||
            value.Contains("..", StringComparison.Ordinal) ||
            value.Contains("@{", StringComparison.Ordinal)) return false;

        var name = value["ref: refs/".Length..];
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
