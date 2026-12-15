using System.Buffers;
using System.Text;

namespace ExpressThat.LovelyGit.Services.Git.SparseCheckout;

internal sealed partial class NativeSparseCheckoutReader
{
    private static ReadOnlySpan<byte> Utf32BigEndianPreamble => [0, 0, 0xfe, 0xff];

    private static PatternText? TryReadUtf8Patterns(
        string path, int length, CancellationToken cancellationToken)
    {
        // Normalize in the input buffer and allocate the final UTF-16 text once.
        var bytes = GC.AllocateUninitializedArray<byte>(length);
        using var stream = new FileStream(
            path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete,
            bufferSize: 1, FileOptions.SequentialScan);
        var read = 0;
        while (read < length)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var chunk = stream.Read(bytes.AsSpan(read, Math.Min(length - read, 64 * 1024)));
            if (chunk == 0) return null;
            read += chunk;
        }
        if (stream.Length != length) return null;
        cancellationToken.ThrowIfCancellationRequested();

        ReadOnlySpan<byte> input = bytes.AsSpan(0, read);
        if (input.StartsWith(Encoding.UTF8.Preamble))
        {
            input = input[Encoding.UTF8.Preamble.Length..];
        }
        else if (input.StartsWith(Encoding.Unicode.Preamble) ||
                 input.StartsWith(Encoding.BigEndianUnicode.Preamble) ||
                 input.StartsWith(Utf32BigEndianPreamble))
        {
            // Let StreamReader decode UTF-16 and UTF-32. The little-endian
            // variants share the FF FE prefix.
            return null;
        }

        var written = 0;
        var count = 0;
        while (!input.IsEmpty)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var end = input.IndexOf((byte)'\n');
            var line = end < 0 ? input : input[..end];
            input = end < 0 ? default : input[(end + 1)..];
            line = line[Ascii.Trim(line)];
            if (!line.IsEmpty && (line[0] >= 128 || line[^1] >= 128))
            {
                line = TrimUnicodeEdges(line);
            }
            if (line.IsEmpty || line[0] == (byte)'#') continue;

            if (count != 0) bytes[written++] = (byte)'\n';
            line.CopyTo(bytes.AsSpan(written));
            written += line.Length;
            count++;
        }
        return new PatternText(Encoding.UTF8.GetString(bytes, 0, written), count);
    }

    // UTF-8 continuation bytes never contain a newline or an ASCII space.
    // Decode only the edges where an additional whitespace rune may occur.
    private static ReadOnlySpan<byte> TrimUnicodeEdges(ReadOnlySpan<byte> line)
    {
        while (Rune.DecodeFromUtf8(line, out var first, out var consumed) == OperationStatus.Done &&
               Rune.IsWhiteSpace(first))
        {
            line = line[consumed..];
        }
        while (Rune.DecodeLastFromUtf8(line, out var last, out var size) == OperationStatus.Done &&
               Rune.IsWhiteSpace(last))
        {
            line = line[..^size];
        }
        return line;
    }
}
