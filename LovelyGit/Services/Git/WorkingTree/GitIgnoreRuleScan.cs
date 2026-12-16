using System.Buffers;
using System.Security.Cryptography;
using System.Text;

namespace ExpressThat.LovelyGit.Services.Git.WorkingTree;

// Git reads byte-oriented rules. Keep original bytes intact, including comments
// in legacy encodings, and compare the UTF-8 rule without allocating each line.
internal sealed class GitIgnoreRuleScan(string pattern)
{
    private readonly byte[] _wanted = Encoding.UTF8.GetBytes(pattern);
    private int _matched;
    private byte _previous;
    private string? _ending;
    private bool _content;

    public bool Listed { get; private set; }
    public bool LaterNegation { get; private set; }
    public byte[] OriginalHash { get; private set; } = [];
    public byte[]? ExpectedHash { get; private set; }

    public byte[] Suffix()
    {
        var ending = _ending ?? Environment.NewLine;
        var separator = !_content || _previous == '\n' ? "" : _previous == '\r' ? "\n" : ending;
        return Encoding.UTF8.GetBytes(separator + pattern + ending);
    }

    public async Task ReadAsync(Stream input, CancellationToken token)
    {
        const int block = 64 * 1024;
        using var digest = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = ArrayPool<byte>.Shared.Rent(block);
        try
        {
            int count;
            while ((count = await input.ReadAtLeastAsync(buffer.AsMemory(0, block), block,
                       throwOnEndOfStream: false, token).ConfigureAwait(false)) > 0)
            {
                var bytes = buffer.AsSpan(0, count);
                digest.AppendData(bytes);
                if (!_content && (bytes.StartsWith(Encoding.Unicode.Preamble) ||
                                  bytes.StartsWith(Encoding.BigEndianUnicode.Preamble)))
                    throw new InvalidDataException("Save the ignore file as UTF-8 before editing.");
                if (!_content && bytes.StartsWith(Encoding.UTF8.Preamble)) bytes = bytes[3..];
                if (bytes.Contains((byte)0))
                    throw new InvalidDataException("The ignore file contains NUL bytes. Save it as UTF-8 before editing.");
                if (!bytes.IsEmpty) ReadBlock(bytes);
            }
            if (_matched == _wanted.Length) RecordMatch();
            OriginalHash = digest.GetCurrentHash();
            digest.AppendData(Suffix());
            ExpectedHash = digest.GetHashAndReset();
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    private void ReadBlock(ReadOnlySpan<byte> bytes)
    {
        _content = true;
        while (!bytes.IsEmpty)
        {
            var end = bytes.IndexOf((byte)'\n');
            // Only discard a carriage return at a line ending. A split CRLF
            // starts the next block with LF, while an embedded CR is data.
            if (_previous == '\r' && end != 0) _matched = -1;
            var part = end < 0 ? bytes : bytes[..end];
            if (_matched == 0 && Listed && part.StartsWith("!"u8)) LaterNegation = true;
            if (!part.IsEmpty) _previous = part[^1];
            if (_matched >= 0)
            {
                var rest = _wanted.AsSpan(_matched);
                if (part.EndsWith("\r"u8)) part = part[..^1];
                _matched = rest.StartsWith(part) ? _matched + part.Length : -1;
            }
            if (end < 0) break;
            if (_matched == _wanted.Length) RecordMatch();
            _ending ??= _previous == '\r' ? "\r\n" : "\n";
            _previous = (byte)'\n';
            _matched = 0;
            bytes = bytes[(end + 1)..];
        }
    }

    private void RecordMatch()
    {
        Listed = true;
        LaterNegation = false;
    }
}
