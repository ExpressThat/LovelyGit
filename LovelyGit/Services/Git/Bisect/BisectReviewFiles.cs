using System.Buffers;
using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

namespace ExpressThat.LovelyGit.Services.Git.Bisect;

internal static class BisectReviewFiles
{
    // Even the quoted result with a SHA-256 id and a UTF-8 BOM fits in this prefix.
    private const int PrefixLength = 96;
    private const int BlockSize = 32 * 1024;

    internal static bool IsFile(string path)
    {
        if (!Path.Exists(path)) return false;
        if (Directory.Exists(path))
            throw new InvalidDataException($"Expected a file at {Path.GetFileName(path)}. Check the bisect metadata.");
        return true;
    }

    internal static void Append(
        string directory,
        IncrementalHash review,
        GitBisectState state,
        GitObjectFormat format,
        CancellationToken token)
    {
        var buffer = ArrayPool<byte>.Shared.Rent(BlockSize);
        try
        {
            AppendFile("BISECT_LOG", parseLog: true);
            AppendFile("BISECT_EXPECTED_REV");
            AppendFile("BISECT_TERMS");
            AppendFile("BISECT_NAMES");
            AppendFile("BISECT_FIRST_PARENT");
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }

        void AppendFile(string name, bool parseLog = false)
        {
            token.ThrowIfCancellationRequested();
            var path = Path.Combine(directory, name);
            Span<byte> size = stackalloc byte[sizeof(long)];
            if (!IsFile(path))
            {
                BinaryPrimitives.WriteInt64LittleEndian(size, -1);
                review.AppendData(size);
                return;
            }

            // Hash exact bytes, including line endings and undecodable subject text.
            // Frame each file so a missing marker differs from a present empty marker.
            using var handle = File.OpenHandle(path, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete, FileOptions.SequentialScan);
            var length = RandomAccess.GetLength(handle);
            BinaryPrimitives.WriteInt64LittleEndian(size, length);
            review.AppendData(size);
            Span<byte> prefix = stackalloc byte[PrefixLength];
            var saved = 0;
            var first = true;
            long offset = 0;
            while (offset < length)
            {
                token.ThrowIfCancellationRequested();
                var count = RandomAccess.Read(handle, buffer.AsSpan(0, (int)Math.Min(length - offset, BlockSize)), offset);
                if (count == 0) throw new EndOfStreamException("Bisect metadata changed. Reload the session.");
                offset += count;
                var block = buffer.AsSpan(0, count);
                review.AppendData(block);
                if (parseLog) ScanLines(block, prefix, ref saved, ref first, state, format);
            }
            if (saved > 0) ReadResult(prefix[..saved], first, state, format);
            if (RandomAccess.GetLength(handle) != length)
                throw new IOException("Bisect metadata changed. Reload the session.");
        }
    }

    private static void ScanLines(
        ReadOnlySpan<byte> block, Span<byte> prefix, ref int saved, ref bool first,
        GitBisectState state, GitObjectFormat format)
    {
        while (!block.IsEmpty)
        {
            var end = block.IndexOf((byte)'\n');
            if (end >= 0 && saved == 0)
            {
                ReadResult(block[..Math.Min(end, PrefixLength)], first, state, format);
            }
            else
            {
                // A line may span many reads. Never retain the rest of a long subject.
                var take = Math.Min(prefix.Length - saved, end < 0 ? block.Length : end);
                block[..take].CopyTo(prefix[saved..]);
                saved += take;
                if (end < 0) return;
                ReadResult(prefix[..saved], first, state, format);
                saved = 0;
            }
            first = false;
            block = block[(end + 1)..];
        }
    }

    private static void ReadResult(
        ReadOnlySpan<byte> line, bool first, GitBisectState state, GitObjectFormat format)
    {
        if (first && line.StartsWith(Encoding.UTF8.Preamble)) line = line[Encoding.UTF8.Preamble.Length..];
        ReadOnlySpan<byte> quoted = "# first 'bad' commit: ["u8;
        ReadOnlySpan<byte> legacy = "# first bad commit: ["u8;
        if (line.StartsWith(quoted)) line = line[quoted.Length..];
        else if (line.StartsWith(legacy)) line = line[legacy.Length..];
        else return;

        var end = line.IndexOf((byte)']');
        if (end > 0 && GitObjectId.TryParseAscii(line[..end], format, out var id))
            state.FirstBadCommit = id.ToString();
    }
}
