using System.Buffers;

namespace ExpressThat.LovelyGit.Services.Git.WorkingTree;

internal static class WorkingTreeStatusSnapshotIndexer
{
    public static SnapshotCounts Build(
        string rawPath,
        string stagedPath,
        string unstagedPath,
        string untrackedPath,
        string unmergedPath,
        CancellationToken cancellationToken)
    {
        using var input = new BufferedByteReader(rawPath);
        using var staged = CreateWriter(stagedPath);
        using var unstaged = CreateWriter(unstagedPath);
        using var untracked = CreateWriter(untrackedPath);
        using var unmerged = CreateWriter(unmergedPath);
        var counts = new MutableCounts();
        while (input.TryRead(out var x))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var recordOffset = input.Position - 1;
            if (!input.TryRead(out var y) || !input.TryRead(out _)) break;
            input.SkipThroughNul();
            if (x is (byte)'R' or (byte)'C' || y is (byte)'R' or (byte)'C')
                input.SkipThroughNul();
            AddOffsets(x, y, recordOffset, staged, unstaged, untracked, unmerged, counts);
        }

        return counts.ToImmutable();
    }

    private static void AddOffsets(
        byte x,
        byte y,
        long offset,
        BinaryWriter staged,
        BinaryWriter unstaged,
        BinaryWriter untracked,
        BinaryWriter unmerged,
        MutableCounts counts)
    {
        if (x == '?' && y == '?')
        {
            untracked.Write(offset);
            counts.Untracked++;
            return;
        }

        if (IsUnmerged(x, y))
        {
            unmerged.Write(offset);
            counts.Unmerged++;
            return;
        }

        if (x != ' ')
        {
            staged.Write(offset);
            counts.Staged++;
        }

        if (y != ' ')
        {
            unstaged.Write(offset);
            counts.Unstaged++;
        }
    }

    private static bool IsUnmerged(byte x, byte y) =>
        x == 'U' || y == 'U' || (x == 'A' && y == 'A') || (x == 'D' && y == 'D');

    private static BinaryWriter CreateWriter(string path) =>
        new(new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read, 65_536));

    private sealed class MutableCounts
    {
        public int Staged;
        public int Unstaged;
        public int Untracked;
        public int Unmerged;

        public SnapshotCounts ToImmutable() => new(Staged, Unstaged, Untracked, Unmerged);
    }

    internal readonly record struct SnapshotCounts(
        int Staged,
        int Unstaged,
        int Untracked,
        int Unmerged);

    private sealed class BufferedByteReader : IDisposable
    {
        private readonly byte[] _buffer = ArrayPool<byte>.Shared.Rent(65_536);
        private readonly FileStream _stream;
        private int _count;
        private int _offset;

        public BufferedByteReader(string path) =>
            _stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1, FileOptions.SequentialScan);

        public long Position { get; private set; }

        public bool TryRead(out byte value)
        {
            if (_offset == _count)
            {
                _count = _stream.Read(_buffer);
                _offset = 0;
                if (_count == 0)
                {
                    value = 0;
                    return false;
                }
            }

            value = _buffer[_offset++];
            Position++;
            return true;
        }

        public void SkipThroughNul()
        {
            while (TryRead(out var value) && value != 0)
            {
            }
        }

        public void Dispose()
        {
            _stream.Dispose();
            ArrayPool<byte>.Shared.Return(_buffer);
        }
    }
}
