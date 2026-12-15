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
        {
            var name = value[5..];
            return name.StartsWith("refs/", StringComparison.Ordinal) &&
                   !name.EndsWith('.') &&
                   !name.Contains("..", StringComparison.Ordinal) &&
                   !name.Contains("@{", StringComparison.Ordinal) &&
                   !name.Any(c => c <= ' ' || c == 127 || c is '~' or '^' or ':' or '?' or '*' or '[' or '\\') &&
                   name.Split('/').All(part => part.Length > 0 && !part.StartsWith('.') &&
                       !part.EndsWith(".lock", StringComparison.Ordinal));
        }

        var format = await GitRepositoryDiscovery.ReadObjectFormatAsync(paths.GitDirectory, CancellationToken.None)
            .ConfigureAwait(false);
        return GitObjectId.TryParse(value.AsSpan(), format, out _);
    }
}
