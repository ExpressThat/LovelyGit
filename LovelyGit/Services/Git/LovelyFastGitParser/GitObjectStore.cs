using System.IO.Compression;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Packs;

namespace ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

internal sealed partial class GitObjectStore : IDisposable
{
    private readonly IReadOnlyList<string> _objectDirectories;
    private readonly GitObjectFormat _objectFormat;
    private readonly GitPackReader _packReader;
    private readonly SemaphoreSlim _packIndexesLock = new(1, 1);
    private readonly object _packIndexSnapshotsGate = new();
    private readonly object _looseObjectIndexGate = new();
    private PackIndexSnapshot? _packIndexes;
    private HashSet<string>? _looseObjectIds;
    private bool _looseObjectIndexLoaded;
    private bool _looseObjectIndexTooLarge;

    public GitObjectStore(string gitDirectory, GitObjectFormat objectFormat)
    {
        _objectDirectories = GitAlternateObjectDirectoryReader.Read(gitDirectory);
        _cacheDirectory = _objectDirectories.Count > 0 ? _objectDirectories[0] : null;
        _objectFormat = objectFormat;
        _packReader = new GitPackReader(objectFormat);
    }

    public async Task<GitObjectData> ReadObjectAsync(GitObjectId id, CancellationToken cancellationToken)
    {
        return await ReadObjectAsync(id, cacheObject: true, cancellationToken).ConfigureAwait(false);
    }

    public async Task<GitObjectData> ReadObjectAsync(
        GitObjectId id,
        bool cacheObject,
        CancellationToken cancellationToken,
        bool reuseCommitForDetails = false)
    {
        var scope = Volatile.Read(ref _cacheScope);
        if (TryReadCached(id, scope, out var cached, reuseCommitForDetails))
        {
            return cached;
        }

        var loose = await TryReadLooseObjectAsync(id, cancellationToken).ConfigureAwait(false);
        if (loose is { } looseObject)
        {
            if (ShouldCache(cacheObject, looseObject))
            {
                CacheObject(id, scope, looseObject);
            }

            return looseObject;
        }

        var packed = await TryReadPackedObjectAsync(id, cacheObject, cancellationToken).ConfigureAwait(false);
        if (packed is { } packedObject)
        {
            if (ShouldCache(cacheObject, packedObject))
            {
                CacheObject(id, scope, packedObject);
            }

            return packedObject;
        }

        throw MissingObject(id);
    }

    public async ValueTask<GitObjectData> ReadObjectWithoutCachingAsync(
        GitObjectId id,
        CancellationToken cancellationToken)
    {
        var scope = Volatile.Read(ref _cacheScope);
        if (TryReadCached(id, scope, out var cached))
        {
            return cached;
        }

        var loose = await TryReadLooseObjectAsync(id, cancellationToken).ConfigureAwait(false);
        if (loose is { } looseObject)
        {
            return looseObject;
        }

        var packed = await TryReadPackedObjectAsync(id, cacheObject: false, cancellationToken).ConfigureAwait(false);
        return packed
            ?? throw MissingObject(id);
    }

    public async ValueTask<GitObjectData> ReadObjectWithTransientPackCacheAsync(
        GitObjectId id,
        CancellationToken cancellationToken)
    {
        var scope = Volatile.Read(ref _cacheScope);
        if (TryReadCached(id, scope, out var cached))
        {
            return cached;
        }

        var loose = await TryReadLooseObjectAsync(id, cancellationToken).ConfigureAwait(false);
        if (loose is { } looseObject)
        {
            return looseObject;
        }

        var packed = await TryReadPackedObjectAsync(id, cacheObject: true, cancellationToken)
            .ConfigureAwait(false);
        return packed
            ?? throw MissingObject(id);
    }

    public void ClearObjectCaches()
    {
        Volatile.Write(ref _cacheScope, new object());
        _packReader.ClearObjectCache();
        RefreshLooseIndexAfterMiss();
    }

    internal long PackObjectCacheBytes => _packReader.CachedObjectBytes;

    internal int OpenPackFileCount => _packReader.OpenPackFileCount;

    private async Task<GitObjectData?> TryReadLooseObjectAsync(GitObjectId id, CancellationToken cancellationToken)
    {
        var value = id.Value;
        if (!MightHaveLooseObject(value))
        {
            return null;
        }

        foreach (var objectDirectory in _objectDirectories)
        {
            var path = Path.Combine(objectDirectory, value[..2], value[2..]);
            if (!File.Exists(path))
            {
                continue;
            }

            await using var file = File.OpenRead(path);
            await using var zlib = new ZLibStream(file, CompressionMode.Decompress);
            using var inflated = new MemoryStream();
            // The default copy buffer can rent 128 KiB even for a tiny commit or tree.
            var bufferSize = file.Length <= 16 * 1024 ? 16 * 1024 : 81_920;
            await zlib.CopyToAsync(inflated, bufferSize, cancellationToken).ConfigureAwait(false);
            if (inflated.TryGetBuffer(out var buffer))
            {
                return ParseLooseObject(buffer.AsSpan(0, checked((int)inflated.Length)));
            }

            return ParseLooseObject(inflated.ToArray());
        }

        return null;
    }

    private static GitObjectData ParseLooseObject(ReadOnlySpan<byte> inflated)
    {
        var zeroIndex = inflated.IndexOf((byte)0);
        if (zeroIndex <= 0)
        {
            throw new InvalidDataException("Loose object has no header terminator.");
        }

        var header = inflated[..zeroIndex];
        var spaceIndex = header.IndexOf((byte)' ');
        if (spaceIndex <= 0)
        {
            throw new InvalidDataException("Loose object header is invalid.");
        }

        var kind = ParseKind(header[..spaceIndex]);
        var data = inflated[(zeroIndex + 1)..].ToArray();
        return new GitObjectData(kind, data);
    }

    private static GitObjectKind ParseKind(ReadOnlySpan<byte> value)
    {
        if (value.SequenceEqual("commit"u8))
        {
            return GitObjectKind.Commit;
        }

        if (value.SequenceEqual("tree"u8))
        {
            return GitObjectKind.Tree;
        }

        if (value.SequenceEqual("blob"u8))
        {
            return GitObjectKind.Blob;
        }

        if (value.SequenceEqual("tag"u8))
        {
            return GitObjectKind.Tag;
        }

        throw new InvalidDataException($"Unsupported Git object type: {System.Text.Encoding.ASCII.GetString(value)}");
    }

    internal void RetireCurrentPackIndexes()
    {
        lock (_packIndexSnapshotsGate)
        {
            if (Volatile.Read(ref _packIndexes) is { } indexes)
            {
                Volatile.Write(ref _packIndexes, null);
                RetirePackIndexesCore(indexes);
            }
        }
    }

    public void Dispose()
    {
        RetireCurrentPackIndexes();
        _packIndexesLock.Dispose();
        _packReader.Dispose();
    }
}
