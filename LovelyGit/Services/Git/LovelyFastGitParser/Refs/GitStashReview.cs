using System.Buffers;
using System.Buffers.Text;

namespace ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Refs;

internal static class GitStashReview
{
    private const int BlockSize = 8192;
    private static readonly SearchValues<byte> Hex = SearchValues.Create("0123456789abcdefABCDEF"u8);

    // A selector is relative to the newest entry. Stop at the requested record,
    // retaining only its header even if a message spans many blocks.
    public static bool Matches(
        string gitDirectory, int index, GitObjectId expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (index < 0) return false;
        var path = Path.Combine(gitDirectory, "logs", "refs", "stash");
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete, bufferSize: 1, FileOptions.RandomAccess);
            return Matches(stream, index, expected, cancellationToken);
        }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException)
        {
            return false;
        }
    }

    private static bool Matches(FileStream stream, int index, GitObjectId expected, CancellationToken token)
    {
        var end = stream.Length;
        if (end == 0) return false;
        var position = end;
        var buffer = ArrayPool<byte>.Shared.Rent(BlockSize);
        try
        {
            // Rare split headers are copied into scratch space. We never materialize messages.
            Span<byte> header = stackalloc byte[4096];
            while (position > 0)
            {
                token.ThrowIfCancellationRequested();
                var count = (int)Math.Min(position, BlockSize);
                position -= count;
                var block = buffer.AsSpan(0, count);
                stream.Position = position;
                stream.ReadExactly(block);
                if (end == position + count && block[^1] != '\n') return false;

                while (!block.IsEmpty)
                {
                    var search = end == position + block.Length ? block[..^1] : block;
                    var start = search.LastIndexOf((byte)'\n') + 1;
                    if (start == 0 && position != 0) break;
                    var offset = position + start;
                    var length = (int)Math.Min(end - offset, header.Length);
                    if (length <= 0) return false;
                    scoped ReadOnlySpan<byte> line;
                    if (start + length <= block.Length)
                    {
                        line = block.Slice(start, length);
                    }
                    else
                    {
                        stream.Position = offset;
                        stream.ReadExactly(header[..length]);
                        line = header[..length];
                    }
                    if (!TryGetTarget(line, expected.Value.Length, out var target)) return false;
                    if (index == 0)
                        return GitObjectId.TryParseAscii(target, expected.ObjectFormat, out var actual) &&
                            actual == expected;
                    index--;
                    end = offset;
                    block = block[..start];
                }
            }
            return false;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    private static bool TryGetTarget(ReadOnlySpan<byte> line, int length, out ReadOnlySpan<byte> target)
    {
        target = default;
        var second = length + 1;
        if (line.Length <= second * 2 || line[length] != ' ' || line[second + length] != ' ' ||
            line[..length].ContainsAnyExcept(Hex) || line.Slice(second, length).ContainsAnyExcept(Hex))
            return false;

        // A malformed or incomplete record could shift Git's numbering. Fail closed.
        var metadata = line[(second * 2)..];
        var email = metadata.IndexOf("> "u8);
        if (email < 0 || !metadata[..email].Contains((byte)'<')) return false;
        var time = metadata[(email + 2)..];
        if (!Utf8Parser.TryParse(time, out ulong _, out var digits)) return false;
        var zone = time[digits..];
        if (zone.Length < 7 || zone[0] != ' ' || zone[1] is not ((byte)'+' or (byte)'-') ||
            zone[2..6].ContainsAnyExceptInRange((byte)'0', (byte)'9') ||
            zone[6] is not ((byte)'\t' or (byte)'\n' or (byte)'\r')) return false;

        target = line.Slice(second, length);
        return true;
    }
}
