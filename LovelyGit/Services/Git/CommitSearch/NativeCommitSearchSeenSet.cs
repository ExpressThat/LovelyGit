using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

namespace ExpressThat.LovelyGit.Services.Git.CommitSearch;

internal sealed class NativeCommitSearchSeenSet
{
    private const int EntriesPerBlock = 1_024;
    private const int InitialBucketCount = 256;
    private readonly GitObjectFormat _format;
    private readonly int _textLength;
    private readonly List<byte[]> _blocks = [];
    private readonly List<int[]> _hashBlocks = [];
    private int[] _buckets = new int[InitialBucketCount];
    private int _count;

    public NativeCommitSearchSeenSet(GitObjectFormat format)
    {
        _format = format;
        _textLength = GitObjectId.GetTextLength(format);
    }

    public int Count => _count;

    internal long CapacityBytes =>
        (long)_blocks.Count * EntriesPerBlock * _textLength
        + ((long)_hashBlocks.Count * EntriesPerBlock * sizeof(int))
        + ((long)_buckets.Length * sizeof(int));

    public bool Add(GitObjectId id)
    {
        if (id.ObjectFormat != _format)
        {
            throw new ArgumentException("Object ID format does not match the set.", nameof(id));
        }

        var value = id.Value.AsSpan();
        var hash = StringComparer.Ordinal.GetHashCode(id.Value);
        var bucket = FindBucket(value, hash, _buckets);
        if (_buckets[bucket] != 0) return false;
        if (((_count + 1L) * 10) > ((long)_buckets.Length * 7))
        {
            ResizeBuckets();
            bucket = FindEmptyBucket(hash, _buckets);
        }

        if ((_count % EntriesPerBlock) == 0)
        {
            _blocks.Add(GC.AllocateUninitializedArray<byte>(EntriesPerBlock * _textLength));
            _hashBlocks.Add(GC.AllocateUninitializedArray<int>(EntriesPerBlock));
        }

        var index = _count++;
        var destination = GetStoredValue(index);
        for (var offset = 0; offset < value.Length; offset++)
        {
            destination[offset] = (byte)value[offset];
        }
        SetStoredHash(index, hash);
        _buckets[bucket] = index + 1;
        return true;
    }

    private void ResizeBuckets()
    {
        var replacement = new int[_buckets.Length * 2];
        for (var index = 0; index < _count; index++)
        {
            var bucket = FindEmptyBucket(GetStoredHash(index), replacement);
            replacement[bucket] = index + 1;
        }
        _buckets = replacement;
    }

    private int FindBucket(ReadOnlySpan<char> value, int hash, int[] buckets)
    {
        var bucket = hash & (buckets.Length - 1);
        while (buckets[bucket] is var entry && entry != 0)
        {
            var index = entry - 1;
            if (GetStoredHash(index) == hash && StoredEquals(index, value)) break;
            bucket = (bucket + 1) & (buckets.Length - 1);
        }
        return bucket;
    }

    private static int FindEmptyBucket(int hash, int[] buckets)
    {
        var bucket = hash & (buckets.Length - 1);
        while (buckets[bucket] != 0) bucket = (bucket + 1) & (buckets.Length - 1);
        return bucket;
    }

    private bool StoredEquals(int index, ReadOnlySpan<char> value)
    {
        var stored = GetStoredValue(index);
        for (var offset = 0; offset < value.Length; offset++)
        {
            if (stored[offset] != value[offset]) return false;
        }
        return true;
    }

    private Span<byte> GetStoredValue(int index)
    {
        var block = _blocks[index / EntriesPerBlock];
        var offset = (index % EntriesPerBlock) * _textLength;
        return block.AsSpan(offset, _textLength);
    }

    private int GetStoredHash(int index) =>
        _hashBlocks[index / EntriesPerBlock][index % EntriesPerBlock];

    private void SetStoredHash(int index, int hash) =>
        _hashBlocks[index / EntriesPerBlock][index % EntriesPerBlock] = hash;
}
