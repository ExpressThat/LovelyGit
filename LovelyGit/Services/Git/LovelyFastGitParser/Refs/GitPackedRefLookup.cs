using System.Buffers;
using System.Text;

namespace ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Refs;

// Single-target lookup for status, comparisons and operation checks. Git sorts
// packed names by byte order, which can differ from UTF-16 ordinal order.
internal static class GitPackedRefLookup
{
    private const int BlockSize = 16 * 1024;

    public static async Task<GitObjectId?> FindAsync(
        string gitDirectory, string refName, GitObjectFormat format, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var path = Path.Combine(gitDirectory, "packed-refs");
        if (!File.Exists(path)) return null;

        await using var file = new FileStream(path, FileMode.Open, FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete, bufferSize: 1,
            FileOptions.Asynchronous | FileOptions.RandomAccess);
        var end = file.Length;
        if (end == 0) return null;
        var name = Encoding.UTF8.GetBytes(refName);
        // Always fit a complete matching record, including a possible BOM and CRLF.
        var size = Math.Max(BlockSize, name.Length + GitObjectId.GetTextLength(format) + 6);
        var buffer = ArrayPool<byte>.Shared.Rent(size);
        try
        {
            var block = buffer.AsMemory(0, size);
            var count = await ReadBlockAsync(file, block, 0, end, token).ConfigureAwait(false);
            long start = 0;
            if (count < end && IsSorted(block.Span[..count]))
            {
                // Both bounds are record boundaries. Only discard a range if
                // a complete record can be compared within the probe page.
                while (end - start > size)
                {
                    var probe = start + (end - start) / 2;
                    count = await ReadBlockAsync(file, block, probe, end, token).ConfigureAwait(false);
                    if (!TryProbe(block.Span[..count], name, out var offset, out var next, out var order))
                        break;
                    if (order < 0) start = probe + next;
                    else if (order > 0) end = probe + offset;
                    else return ParseTarget(block.Span[offset..next], format);
                }
                count = 0;
            }

            // Unsorted files and unusually long records use a bounded scan.
            // Re-read only the incomplete last line of a page, skipping a
            // longer line in place when it cannot possibly match the target.
            var skipRemainder = false;
            while (start < end)
            {
                if (count == 0)
                    count = await ReadBlockAsync(file, block, start, end, token).ConfigureAwait(false);
                var bytes = block.Span[..count];
                var consumed = 0;
                while (consumed < count)
                {
                    var remainder = bytes[consumed..];
                    var newline = remainder.IndexOf((byte)'\n');
                    if (newline < 0 && start + count < end)
                    {
                        if (consumed == 0)
                        {
                            skipRemainder = true;
                            consumed = count;
                        }
                        break;
                    }

                    var line = newline < 0 ? remainder : remainder[..newline];
                    if (start + consumed == 0 && line.StartsWith(Encoding.UTF8.Preamble)) line = line[3..];
                    if (!skipRemainder && TryName(line, out var candidate) && candidate.SequenceEqual(name))
                        return ParseTarget(line, format);
                    skipRemainder = false;
                    consumed = newline < 0 ? count : consumed + newline + 1;
                }
                start += consumed;
                count = 0;
            }
            return null;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    private static async ValueTask<int> ReadBlockAsync(
        FileStream file, Memory<byte> block, long start, long end, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var count = (int)Math.Min(block.Length, end - start);
        file.Position = start;
        await file.ReadExactlyAsync(block[..count], token).ConfigureAwait(false);
        return count;
    }

    private static bool IsSorted(ReadOnlySpan<byte> block)
    {
        if (block.StartsWith(Encoding.UTF8.Preamble)) block = block[3..];
        var newline = block.IndexOf((byte)'\n');
        if (newline < 0 || !block.StartsWith("# pack-refs with: "u8)) return false;
        var header = block[..newline].TrimEnd((byte)'\r');
        foreach (var word in header.Split((byte)' '))
        {
            if (header[word].SequenceEqual("sorted"u8)) return true;
        }
        return false;
    }

    private static bool TryProbe(
        ReadOnlySpan<byte> block, ReadOnlySpan<byte> name, out int offset, out int next, out int order)
    {
        // The first record may be partial. A peeled tag line has no ref name.
        offset = block.IndexOf((byte)'\n') + 1;
        next = order = 0;
        while (offset > 0 && offset < block.Length)
        {
            var length = block[offset..].IndexOf((byte)'\n');
            if (length < 0) break;
            next = offset + length + 1;
            if (TryName(block.Slice(offset, length), out var candidate))
            {
                order = candidate.SequenceCompareTo(name);
                return true;
            }
            offset = next;
        }
        return false;
    }

    private static bool TryName(ReadOnlySpan<byte> line, out ReadOnlySpan<byte> name)
    {
        name = default;
        if (line.IsEmpty || line[0] is (byte)'#' or (byte)'^') return false;
        var space = line.IndexOf((byte)' ');
        if (space < 1) return false;
        name = line[(space + 1)..].TrimEnd((byte)'\r');
        return name.StartsWith("refs/"u8);
    }

    private static GitObjectId? ParseTarget(ReadOnlySpan<byte> line, GitObjectFormat format) =>
        GitObjectId.TryParseAscii(line[..line.IndexOf((byte)' ')], format, out var target) ? target : null;
}
