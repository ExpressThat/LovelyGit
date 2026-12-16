namespace ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Refs;

internal static class GitRefTargetNameReader
{
    private const int ParallelReadThreshold = 16;
    private const int MaximumConcurrentReads = 32;

    public static async Task<string?> FindBranchNameAsync(
        string gitDirectory,
        GitObjectFormat objectFormat,
        GitObjectId target,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (target.ObjectFormat != objectFormat) return null;
        var local = await FindLooseAsync(
                Path.Combine(gitDirectory, "refs", "heads"),
                objectFormat,
                target,
                cancellationToken)
            .ConfigureAwait(false);
        // Packing a branch must not change its priority. A packed local
        // beats any remote, so we can often skip the entire remote directory.
        var packed = new PackedMatches(gitDirectory, target.Value, local);
        var path = Path.Combine(gitDirectory, "packed-refs");
        if (File.Exists(path))
        {
            try
            {
                await PooledTextLineReader.ReadOnWorkerAsync(
                    path, packed, static (line, matches) => matches.Consider(line), cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (FileNotFoundException)
            {
                // Concurrent ref maintenance removed the packed file before open.
            }
        }
        cancellationToken.ThrowIfCancellationRequested();
        if (packed.Local != null) return packed.Local;

        var remote = await FindLooseAsync(
                Path.Combine(gitDirectory, "refs", "remotes"),
                objectFormat,
                target,
                cancellationToken)
            .ConfigureAwait(false);
        return remote == null || (packed.Remote != null && string.CompareOrdinal(packed.Remote, remote) < 0)
            ? packed.Remote
            : remote;
    }

    private static async Task<string?> FindLooseAsync(
        string directory,
        GitObjectFormat objectFormat,
        GitObjectId target,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!Directory.Exists(directory))
        {
            return null;
        }

        var paths = Directory.GetFiles(directory, "*", SearchOption.AllDirectories);
        cancellationToken.ThrowIfCancellationRequested();
        string? match = null;
        if (paths.Length < ParallelReadThreshold)
        {
            foreach (var path in paths)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var name = MatchingName(directory, path, objectFormat, target);
                if (name != null && (match == null || string.CompareOrdinal(name, match) < 0))
                    match = name;
            }
            return match;
        }

        var matchLock = new object();
        var options = new ParallelOptions
        {
            CancellationToken = cancellationToken,
            MaxDegreeOfParallelism = MaximumConcurrentReads,
        };
        await Parallel.ForAsync(0, paths.Length, options, (index, _) =>
        {
            var name = MatchingName(directory, paths[index], objectFormat, target);
            if (name != null)
            {
                lock (matchLock)
                {
                    if (match == null || string.CompareOrdinal(name, match) < 0) match = name;
                }
            }
            return ValueTask.CompletedTask;
        }).ConfigureAwait(false);
        return match;
    }

    private static string? MatchingName(
        string directory, string path, GitObjectFormat format, GitObjectId target)
    {
        if (path.EndsWith(".lock", StringComparison.Ordinal) ||
            !GitLooseRefReader.TryReadObjectId(path, format, out var candidate) ||
            candidate != target) return null;
        var name = Path.GetRelativePath(directory, path).Replace(Path.DirectorySeparatorChar, '/');
        return RepositoryRootCheck.IsValidRefName("refs/" + name) ? name : null;
    }

    private sealed class PackedMatches(string gitDirectory, string target, string? local)
    {
        private const string Heads = "refs/heads/";
        private const string Remotes = "refs/remotes/";
        public string? Local { get; private set; } = local;
        public string? Remote { get; private set; }

        public void Consider(ReadOnlySpan<char> line)
        {
            // Compare the hex field in place. Construct neither an object ID
            // nor a name for the other commits in a large packed-refs file.
            if (line.Length <= target.Length || line[target.Length] != ' ' ||
                !line[..target.Length].Equals(target, StringComparison.OrdinalIgnoreCase)) return;

            var fullName = line[(target.Length + 1)..];
            if (fullName.StartsWith(Heads, StringComparison.Ordinal))
            {
                Local = Choose(fullName, Heads.Length, Local);
            }
            else if (Local == null && fullName.StartsWith(Remotes, StringComparison.Ordinal))
            {
                Remote = Choose(fullName, Remotes.Length, Remote);
            }
        }

        private string? Choose(ReadOnlySpan<char> fullName, int prefixLength, string? current)
        {
            var name = fullName[prefixLength..];
            if (current != null && name.SequenceCompareTo(current) >= 0) return current;
            if (!RepositoryRootCheck.IsValidRefName(fullName)) return current;

            // A newer loose file wins even when it points at a different commit.
            var path = Path.Combine(gitDirectory, fullName.ToString());
            return File.Exists(path) ? current : name.ToString();
        }
    }
}
