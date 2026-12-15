using System.Buffers;
using Microsoft.Win32.SafeHandles;

namespace ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.CommitGraph;

// A deep walk fetches a data record and parent ID at essentially random
// positions per commit. All layers of one reader share a single bounded cache.
// The owning reader serializes reads and disposal under its existing lock.
internal sealed class CommitGraphPageCache : IDisposable
{
    internal const int PageSize = 8192;
    internal const int MaximumPages = 256;
    private const int DirectReads = 64;
    private readonly Dictionary<(SafeFileHandle File, long Offset), byte[]> _pages = [];
    private int _remaining = DirectReads;
    private bool _disposed;

    internal int Count => _pages.Count;

    public void Read(SafeFileHandle file, long length, Span<byte> destination, long offset)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (offset < 0 || offset > length - destination.Length)
            throw new EndOfStreamException("Commit-graph is truncated.");

        var start = offset & ~(PageSize - 1L);
        var relative = (int)(offset - start);
        if (_remaining > 0 || relative + destination.Length > PageSize)
        {
            if (_remaining > 0) _remaining--;
            ReadExactly(file, destination, offset);
            return;
        }

        if (!_pages.TryGetValue((file, start), out var page))
        {
            // Avoid repeatedly evicting useful pages on graphs larger than the budget.
            if (_pages.Count == MaximumPages)
            {
                ReadExactly(file, destination, offset);
                return;
            }

            page = ArrayPool<byte>.Shared.Rent(PageSize);
            try
            {
                var size = (int)Math.Min(length - start, PageSize);
                ReadExactly(file, page.AsSpan(0, size), start);
                _pages.Add((file, start), page);
            }
            catch
            {
                ArrayPool<byte>.Shared.Return(page);
                throw;
            }
        }
        page.AsSpan(relative, destination.Length).CopyTo(destination);
    }

    internal static void ReadExactly(SafeFileHandle file, Span<byte> destination, long offset)
    {
        while (!destination.IsEmpty)
        {
            var read = RandomAccess.Read(file, destination, offset);
            if (read == 0) throw new EndOfStreamException("Commit-graph is truncated.");
            destination = destination[read..];
            offset += read;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        foreach (var page in _pages.Values) ArrayPool<byte>.Shared.Return(page);
        _pages.Clear();
    }
}
