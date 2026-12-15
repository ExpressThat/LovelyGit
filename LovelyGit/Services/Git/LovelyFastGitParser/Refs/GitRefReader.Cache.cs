namespace ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Refs;

internal static partial class GitRefReader
{
    private const int MaximumCachedRepositories = 4;
    private const int MaximumCachedRefs = 10_000;
    private static readonly object CacheLock = new();
    private static readonly Dictionary<CacheKey, LinkedListNode<CacheEntry>> Cache = new();
    private static readonly LinkedList<CacheEntry> CacheLru = new();

    public static async Task<IReadOnlyDictionary<string, GitRawRef>> LoadRefsAsync(
        string gitDirectory,
        GitObjectFormat objectFormat,
        int maxTags,
        CancellationToken cancellationToken) =>
        (await LoadSnapshotAsync(gitDirectory, objectFormat, maxTags, cancellationToken)
            .ConfigureAwait(false)).Refs;

    internal static async Task<Snapshot> LoadSnapshotAsync(
        string gitDirectory,
        GitObjectFormat objectFormat,
        int maxTags,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var key = new CacheKey(Path.GetFullPath(gitDirectory), objectFormat, maxTags);
        var loose = await GitLooseRefFileEnumerator.ReadSummaryRefsAsync(
            key.GitDirectory, objectFormat, maxTags, cancellationToken).ConfigureAwait(false);
        var signature = HashLooseRefs(loose, cancellationToken);
        var cached = GetCached(key);
        if (cached != null && signature == cached.Snapshot.Contents.Loose &&
            await FilesMatchAsync(key.GitDirectory, cached.Snapshot.Contents, cancellationToken)
                .ConfigureAwait(false))
        {
            cancellationToken.ThrowIfCancellationRequested();
            return cached.Snapshot;
        }

        var snapshot = await LoadRefsCoreAsync(
            key.GitDirectory, objectFormat, maxTags, loose, signature, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if (snapshot.Refs.Count <= MaximumCachedRefs) Store(key, snapshot);
        return snapshot;
    }

    private static CacheEntry? GetCached(CacheKey key)
    {
        lock (CacheLock)
        {
            if (!Cache.TryGetValue(key, out var node)) return null;
            CacheLru.Remove(node);
            CacheLru.AddLast(node);
            return node.Value;
        }
    }

    private static void Store(CacheKey key, Snapshot snapshot)
    {
        lock (CacheLock)
        {
            if (Cache.Remove(key, out var existing)) CacheLru.Remove(existing);
            var node = CacheLru.AddLast(new CacheEntry(key, snapshot));
            Cache.Add(key, node);
            while (Cache.Count > MaximumCachedRepositories)
            {
                var oldest = CacheLru.First!;
                CacheLru.RemoveFirst();
                Cache.Remove(oldest.Value.Key);
            }
        }
    }

    private readonly record struct CacheKey(string GitDirectory, GitObjectFormat ObjectFormat, int MaxTags);
    private sealed record CacheEntry(CacheKey Key, Snapshot Snapshot);
    internal readonly record struct Snapshot(IReadOnlyDictionary<string, GitRawRef> Refs, RefContents Contents);
}
