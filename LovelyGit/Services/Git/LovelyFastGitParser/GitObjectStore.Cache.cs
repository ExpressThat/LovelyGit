namespace ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

internal sealed partial class GitObjectStore
{
    private const int ObjectCacheBytes = 8 * 1024 * 1024;
    private const int SharedObjectCacheSize = 4_096;
    private static readonly LruCache<ObjectCacheKey, CachedObject> SharedObjectCache =
        new(SharedObjectCacheSize, ObjectCacheBytes, static value => value.Object.Data.LongLength);

    private readonly string? _cacheDirectory;
    private object _cacheScope = new();

    private readonly record struct ObjectCacheKey(string Directory, GitObjectId Id);
    private readonly record struct CachedObject(object Scope, GitObjectData Object);

    private bool TryReadCached(GitObjectId id, object scope, out GitObjectData data, bool forDetails = false)
    {
        // Diff views share immutable trees and blobs within one object database.
        // Only details may reuse a commit across graph snapshots. Fresh history
        // reads must establish that each commit is still available.
        if (_cacheDirectory != null &&
            SharedObjectCache.TryGet(new ObjectCacheKey(_cacheDirectory, id), out var cached) &&
            (ReferenceEquals(cached.Scope, scope) || forDetails || cached.Object.Kind is GitObjectKind.Blob or GitObjectKind.Tree))
        {
            data = cached.Object;
            return true;
        }

        data = default;
        return false;
    }

    private void CacheObject(GitObjectId id, object scope, GitObjectData data)
    {
        if (_cacheDirectory != null)
        {
            SharedObjectCache.Set(new ObjectCacheKey(_cacheDirectory, id), new CachedObject(scope, data));
        }
    }

    private static bool ShouldCache(bool cacheObject, GitObjectData data) =>
        cacheObject || data.Kind == GitObjectKind.Commit;

    internal static bool IsSharedObjectCached(GitObjectId id) =>
        SharedObjectCache.ContainsKeyMatching(key => key.Id == id);
}
