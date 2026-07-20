using System.Buffers;
using Microsoft.Win32.SafeHandles;

namespace ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Packs;

internal sealed class RandomAccessPackStream : Stream
{
    private const int LookaheadSize = 128;
    [ThreadStatic]
    private static RandomAccessPackStream? _threadCached;
    private SafeFileHandle? _handle;
    private bool _returnToThreadCache;
    private bool _disposed;
    private byte[]? _lookahead;
    private int _lookaheadOffset;
    private int _lookaheadCount;
    private long _position;

    public RandomAccessPackStream(SafeFileHandle handle, long position)
    {
        _handle = handle;
        _position = position;
    }

    internal static RandomAccessPackStream Rent(SafeFileHandle handle, long position)
    {
        var stream = _threadCached;
        if (stream == null)
        {
            stream = new RandomAccessPackStream(handle, position);
        }
        else
        {
            _threadCached = null;
            stream._handle = handle;
            stream._position = position;
            stream._lookaheadOffset = 0;
            stream._lookaheadCount = 0;
            stream._disposed = false;
        }
        stream._returnToThreadCache = true;
        return stream;
    }

    public override bool CanRead => true;
    public override bool CanSeek => false;
    public override bool CanWrite => false;
    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => _position - (_lookaheadCount - _lookaheadOffset);
        set => throw new NotSupportedException();
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        var read = Read(buffer.AsSpan(offset, count));
        return read;
    }

    public override int Read(Span<byte> buffer)
    {
        var buffered = ReadLookahead(buffer);
        if (buffered > 0)
        {
            return buffered;
        }

        var read = RandomAccess.Read(_handle!, buffer, _position);
        _position += read;
        return read;
    }

    public override async ValueTask<int> ReadAsync(
        Memory<byte> buffer,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var buffered = ReadLookahead(buffer.Span);
        if (buffered > 0)
        {
            return buffered;
        }

        var read = await RandomAccess.ReadAsync(_handle!, buffer, _position, cancellationToken)
            .ConfigureAwait(false);
        _position += read;
        return read;
    }

    public override int ReadByte()
    {
        if (_lookaheadOffset >= _lookaheadCount && !FillLookahead())
        {
            return -1;
        }

        return _lookahead![_lookaheadOffset++];
    }

    protected override void Dispose(bool disposing)
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;
        _handle = null;
        if (_returnToThreadCache && _threadCached == null)
        {
            _threadCached = this;
            return;
        }

        var buffer = _lookahead;
        _lookahead = null;
        if (buffer != null)
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
        base.Dispose(disposing);
    }

    private bool FillLookahead()
    {
        _lookahead ??= ArrayPool<byte>.Shared.Rent(LookaheadSize);
        _lookaheadCount = RandomAccess.Read(
            _handle!,
            _lookahead.AsSpan(0, LookaheadSize),
            _position);
        _lookaheadOffset = 0;
        _position += _lookaheadCount;
        return _lookaheadCount > 0;
    }

    private int ReadLookahead(Span<byte> destination)
    {
        var available = _lookaheadCount - _lookaheadOffset;
        if (available <= 0 || destination.IsEmpty)
        {
            return 0;
        }

        var count = Math.Min(available, destination.Length);
        _lookahead!.AsSpan(_lookaheadOffset, count).CopyTo(destination);
        _lookaheadOffset += count;
        return count;
    }

    public override void Flush()
    {
    }

    public override long Seek(long offset, SeekOrigin origin)
    {
        throw new NotSupportedException();
    }

    public override void SetLength(long value)
    {
        throw new NotSupportedException();
    }

    public override void Write(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
    }
}
