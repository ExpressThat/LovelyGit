using System.Buffers;
using System.Text;

namespace ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

internal static class PooledTextLineReader
{
    private const int DefaultBufferSize = 16 * 1024;

    public static async Task ReadAsync<TState>(
        string path,
        TState state,
        ReadOnlySpanAction<char, TState> processLine,
        CancellationToken cancellationToken,
        int bufferSize = DefaultBufferSize)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(bufferSize);
        await using var stream = new FileStream(
            path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete,
            bufferSize, FileOptions.Asynchronous | FileOptions.SequentialScan);
        await ReadAsync(stream, state, processLine, cancellationToken, bufferSize, 1024).ConfigureAwait(false);
    }

    public static async Task ReadAsync<TState>(
        Stream stream,
        TState state,
        ReadOnlySpanAction<char, TState> processLine,
        CancellationToken cancellationToken,
        int bufferSize = DefaultBufferSize,
        int readerBufferSize = DefaultBufferSize)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(bufferSize);
        var buffer = ArrayPool<char>.Shared.Rent(bufferSize);
        StringBuilder? pending = null;
        try
        {
            using var reader = new StreamReader(stream, bufferSize: readerBufferSize, leaveOpen: true);
            int read;
            while ((read = await reader.ReadAsync(
                       buffer.AsMemory(0, bufferSize), cancellationToken).ConfigureAwait(false)) > 0)
            {
                var remaining = buffer.AsSpan(0, read);
                while (true)
                {
                    var newline = remaining.IndexOf('\n');
                    if (newline < 0) break;
                    ProcessSegment(remaining[..newline], ref pending, state, processLine);
                    cancellationToken.ThrowIfCancellationRequested();
                    remaining = remaining[(newline + 1)..];
                }
                if (!remaining.IsEmpty)
                {
                    pending ??= new StringBuilder(remaining.Length + 128);
                    pending.Append(remaining);
                }
            }
            if (pending is { Length: > 0 })
            {
                var line = pending.ToString();
                processLine(TrimCarriageReturn(line), state);
            }
        }
        finally
        {
            ArrayPool<char>.Shared.Return(buffer);
        }
    }

    public static Task ReadOnWorkerAsync<TState>(
        string path,
        TState state,
        ReadOnlySpanAction<char, TState> processLine,
        CancellationToken cancellationToken,
        int bufferSize = DefaultBufferSize)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(bufferSize);
        cancellationToken.ThrowIfCancellationRequested();
        return Task.Run(
            () => Read(path, state, processLine, cancellationToken, bufferSize),
            cancellationToken);
    }

    private static void Read<TState>(
        string path,
        TState state,
        ReadOnlySpanAction<char, TState> processLine,
        CancellationToken cancellationToken,
        int bufferSize)
    {
        var buffer = ArrayPool<char>.Shared.Rent(bufferSize);
        StringBuilder? pending = null;
        try
        {
            using var stream = new FileStream(
                path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete,
                bufferSize, FileOptions.SequentialScan);
            using var reader = new StreamReader(stream);
            int read;
            while ((read = reader.Read(buffer.AsSpan(0, bufferSize))) > 0)
            {
                var remaining = buffer.AsSpan(0, read);
                while (true)
                {
                    var newline = remaining.IndexOf('\n');
                    if (newline < 0) break;
                    ProcessSegment(remaining[..newline], ref pending, state, processLine);
                    cancellationToken.ThrowIfCancellationRequested();
                    remaining = remaining[(newline + 1)..];
                }
                if (!remaining.IsEmpty)
                {
                    pending ??= new StringBuilder(remaining.Length + 128);
                    pending.Append(remaining);
                }
            }
            if (pending is { Length: > 0 })
            {
                var line = pending.ToString();
                processLine(TrimCarriageReturn(line), state);
            }
        }
        finally
        {
            ArrayPool<char>.Shared.Return(buffer);
        }
    }

    private static void ProcessSegment<TState>(
        ReadOnlySpan<char> segment,
        ref StringBuilder? pending,
        TState state,
        ReadOnlySpanAction<char, TState> processLine)
    {
        if (pending == null)
        {
            processLine(TrimCarriageReturn(segment), state);
            return;
        }
        pending.Append(segment);
        var line = pending.ToString();
        processLine(TrimCarriageReturn(line), state);
        pending = null;
    }

    private static ReadOnlySpan<char> TrimCarriageReturn(ReadOnlySpan<char> line) =>
        !line.IsEmpty && line[^1] == '\r' ? line[..^1] : line;
}
