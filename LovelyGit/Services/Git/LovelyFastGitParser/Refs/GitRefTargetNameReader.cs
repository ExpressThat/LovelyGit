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
        var local = await FindLooseAsync(
                Path.Combine(gitDirectory, "refs", "heads"),
                objectFormat,
                target,
                cancellationToken)
            .ConfigureAwait(false);
        if (local != null)
        {
            return local;
        }

        var remote = await FindLooseAsync(
                Path.Combine(gitDirectory, "refs", "remotes"),
                objectFormat,
                target,
                cancellationToken)
            .ConfigureAwait(false);
        if (remote != null)
        {
            return remote;
        }

        return await FindPackedAsync(
            gitDirectory, objectFormat, target, cancellationToken).ConfigureAwait(false);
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
        if (paths.Length < ParallelReadThreshold)
        {
            return FindLooseSequential(directory, paths, objectFormat, target, cancellationToken);
        }

        string? match = null;
        var matchLock = new object();
        var options = new ParallelOptions
        {
            CancellationToken = cancellationToken,
            MaxDegreeOfParallelism = MaximumConcurrentReads,
        };
        await Task.Run(
                () => Parallel.For(0, paths.Length, options, index =>
                {
                    var path = paths[index];
                    if (!GitLooseRefReader.TryReadObjectId(path, objectFormat, out var candidate) ||
                        candidate != target)
                    {
                        return;
                    }

                    var candidateName = RelativeRefName(directory, path);
                    lock (matchLock)
                    {
                        if (match == null || string.CompareOrdinal(candidateName, match) < 0)
                        {
                            match = candidateName;
                        }
                    }
                }),
                cancellationToken)
            .ConfigureAwait(false);
        return match;
    }

    private static string? FindLooseSequential(
        string directory,
        IEnumerable<string> paths,
        GitObjectFormat objectFormat,
        GitObjectId target,
        CancellationToken cancellationToken)
    {
        string? match = null;
        foreach (var path in paths)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (GitLooseRefReader.TryReadObjectId(path, objectFormat, out var candidate) &&
                candidate == target)
            {
                var candidateName = RelativeRefName(directory, path);
                if (match == null || string.CompareOrdinal(candidateName, match) < 0)
                {
                    match = candidateName;
                }
            }
        }

        return match;
    }

    private static string RelativeRefName(string directory, string path) =>
        Path.GetRelativePath(directory, path).Replace('\\', '/');

    private static async Task<string?> FindPackedAsync(
        string gitDirectory,
        GitObjectFormat objectFormat,
        GitObjectId target,
        CancellationToken cancellationToken)
    {
        var path = Path.Combine(gitDirectory, "packed-refs");
        if (!File.Exists(path))
        {
            return null;
        }

        string? localMatch = null;
        string? remoteMatch = null;
        await foreach (var rawLine in File.ReadLinesAsync(path, cancellationToken).ConfigureAwait(false))
        {
            var line = rawLine.AsSpan();
            var separator = line.IndexOf(' ');
            if (separator <= 0 ||
                !GitObjectId.TryParse(line[..separator], objectFormat, out var candidate) ||
                candidate != target)
            {
                continue;
            }

            var fullName = line[(separator + 1)..];
            var kind = fullName.StartsWith("refs/heads/", StringComparison.Ordinal)
                ? GitRefKind.Head
                : fullName.StartsWith("refs/remotes/", StringComparison.Ordinal)
                    ? GitRefKind.Remote
                    : GitRefKind.Other;
            if (kind == GitRefKind.Other || HasLooseOverride(gitDirectory, fullName))
            {
                continue;
            }

            var displayName = GitRefReader.GetDisplayRefName(fullName.ToString(), kind);
            if (kind == GitRefKind.Head)
            {
                if (localMatch == null || string.CompareOrdinal(displayName, localMatch) < 0)
                {
                    localMatch = displayName;
                }
            }
            else if (remoteMatch == null || string.CompareOrdinal(displayName, remoteMatch) < 0)
            {
                remoteMatch = displayName;
            }
        }

        return localMatch ?? remoteMatch;
    }

    private static bool HasLooseOverride(string gitDirectory, ReadOnlySpan<char> fullName) =>
        File.Exists(Path.Combine(
            gitDirectory,
            fullName.ToString().Replace('/', Path.DirectorySeparatorChar)));
}
