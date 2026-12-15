using System.Buffers;

namespace ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Refs;

internal static class GitLooseRefFileEnumerator
{
    private const int MaxConcurrentReads = 32;

    public static async Task<IReadOnlyList<GitLooseRefFile>> ReadSummaryRefsAsync(
        string gitDirectory,
        GitObjectFormat objectFormat,
        int maxTags,
        CancellationToken cancellationToken)
    {
        var refsDirectory = Path.Combine(gitDirectory, "refs");
        var paths = EnumeratePaths(refsDirectory, "heads")
            .Concat(EnumeratePaths(refsDirectory, "remotes"))
            .ToArray();
        var refs = new List<GitLooseRefFile>(paths.Length);
        await ReadPathsAsync(refsDirectory, paths, objectFormat, refs, cancellationToken)
            .ConfigureAwait(false);
        await ReadTagsAsync(
                refsDirectory,
                objectFormat,
                Math.Max(0, maxTags),
                refs,
                cancellationToken)
            .ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        var stashPath = Path.Combine(refsDirectory, "stash");
        if (File.Exists(stashPath) &&
            GitLooseRefReader.TryReadObjectId(stashPath, objectFormat, out var stashTarget))
        {
            refs.Add(new GitLooseRefFile(stashPath, "refs/stash", stashTarget));
        }

        return refs;
    }

    private static async Task ReadPathsAsync(
        string refsDirectory,
        IReadOnlyList<string> paths,
        GitObjectFormat objectFormat,
        List<GitLooseRefFile> refs,
        CancellationToken cancellationToken,
        int limit = int.MaxValue)
    {
        if (paths.Count == 0) return;
        cancellationToken.ThrowIfCancellationRequested();
        if (paths.Count == 1)
        {
            if (ReadOne(paths[0]) is { } item) refs.Add(item);
            return;
        }

        // Keep enumeration order independent of which file opened first.
        var parsed = ArrayPool<GitLooseRefFile?>.Shared.Rent(paths.Count);
        try
        {
            await Parallel.ForAsync(
                0, paths.Count,
                new ParallelOptions
                {
                    CancellationToken = cancellationToken,
                    MaxDegreeOfParallelism = MaxConcurrentReads,
                },
                (index, _) =>
                {
                    parsed[index] = ReadOne(paths[index]);
                    return ValueTask.CompletedTask;
                }).ConfigureAwait(false);

            refs.EnsureCapacity(refs.Count + Math.Min(paths.Count, limit));
            for (var index = 0; index < paths.Count && limit > 0; index++)
            {
                if (parsed[index] is not { } value) continue;
                refs.Add(value);
                limit--;
            }
        }
        finally
        {
            ArrayPool<GitLooseRefFile?>.Shared.Return(parsed, clearArray: true);
        }

        GitLooseRefFile? ReadOne(string path) =>
            GitLooseRefReader.TryReadObjectId(path, objectFormat, out var target)
                ? CreateRef(refsDirectory, path, target) : null;
    }

    private static async Task ReadTagsAsync(
        string refsDirectory,
        GitObjectFormat objectFormat,
        int limit,
        List<GitLooseRefFile> refs,
        CancellationToken cancellationToken)
    {
        if (limit == 0) return;
        using var paths = EnumeratePaths(refsDirectory, "tags").GetEnumerator();
        var remaining = limit;
        while (remaining > 0 && paths.MoveNext())
        {
            var batchSize = Math.Clamp(remaining, MaxConcurrentReads, 512);
            var batch = new List<string>(batchSize) { paths.Current };
            while (batch.Count < batchSize && paths.MoveNext()) batch.Add(paths.Current);
            var before = refs.Count;
            await ReadPathsAsync(refsDirectory, batch, objectFormat, refs, cancellationToken, remaining)
                .ConfigureAwait(false);
            remaining -= refs.Count - before;
        }
    }

    public static IEnumerable<GitLooseRefFile> Enumerate(
        string gitDirectory,
        GitObjectFormat objectFormat,
        int maxTags,
        CancellationToken cancellationToken = default)
    {
        var refsDirectory = Path.Combine(gitDirectory, "refs");
        foreach (var file in EnumerateNamespace(
                     refsDirectory, "heads", objectFormat, int.MaxValue, cancellationToken))
            yield return file;
        foreach (var file in EnumerateNamespace(
                     refsDirectory, "remotes", objectFormat, int.MaxValue, cancellationToken))
            yield return file;
        foreach (var file in EnumerateNamespace(
                     refsDirectory,
                     "tags",
                     objectFormat,
                     Math.Max(0, maxTags),
                     cancellationToken))
            yield return file;

        cancellationToken.ThrowIfCancellationRequested();
        var stashPath = Path.Combine(refsDirectory, "stash");
        if (File.Exists(stashPath) &&
            GitLooseRefReader.TryReadObjectId(stashPath, objectFormat, out var stashTarget))
            yield return new GitLooseRefFile(stashPath, "refs/stash", stashTarget);
    }

    private static IEnumerable<GitLooseRefFile> EnumerateNamespace(
        string refsDirectory,
        string name,
        GitObjectFormat objectFormat,
        int limit,
        CancellationToken cancellationToken)
    {
        if (limit == 0) yield break;
        var count = 0;
        foreach (var path in EnumeratePaths(refsDirectory, name))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!GitLooseRefReader.TryReadObjectId(path, objectFormat, out var target)) continue;
            if (count++ >= limit) yield break;
            yield return CreateRef(refsDirectory, path, target);
        }
    }

    private static IEnumerable<string> EnumeratePaths(string refsDirectory, string name)
    {
        var directory = Path.Combine(refsDirectory, name);
        return Directory.Exists(directory)
            ? Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories)
                .Where(static path => !path.EndsWith(".lock", StringComparison.Ordinal))
            : [];
    }

    private static GitLooseRefFile CreateRef(
        string refsDirectory,
        string path,
        GitObjectId target)
    {
        const string Prefix = "refs/";
        var relativeStart = refsDirectory.Length + 1;
        var fullName = string.Create(
            Prefix.Length + path.Length - relativeStart,
            (path, relativeStart),
            static (destination, state) =>
            {
                Prefix.AsSpan().CopyTo(destination);
                var source = state.path.AsSpan(state.relativeStart);
                var name = destination[Prefix.Length..];
                for (var index = 0; index < source.Length; index++)
                    name[index] = source[index] == '\\' ? '/' : source[index];
            });
        return new GitLooseRefFile(path, fullName, target);
    }
}

internal readonly record struct GitLooseRefFile(
    string Path,
    string FullName,
    GitObjectId Target);
