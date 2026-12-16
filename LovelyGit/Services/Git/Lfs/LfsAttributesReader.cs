using System.Buffers;
using System.Text;

namespace ExpressThat.LovelyGit.Services.Git.Lfs;

internal sealed class LfsAttributesReader(LfsAttributesReader.Lookup? lookup = null)
{
    private const int BufferSize = 16 * 1024;
    private const int MaximumPatterns = 10_000;
    private readonly List<string> _patterns = [];
    private readonly HashSet<string> _seen = new(StringComparer.Ordinal);

    internal sealed class Lookup(string pattern)
    {
        public string Pattern { get; } = pattern;
        public bool Found { get; set; }
    }

    private bool NeedsMore => _patterns.Count < MaximumPatterns || lookup is { Found: false };

    internal static bool CheckAttributesFile(string path)
    {
        FileAttributes attributes;
        try
        {
            attributes = File.GetAttributes(path);
        }
        catch (FileNotFoundException)
        {
            return false;
        }
        if ((attributes & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != 0)
            throw new InvalidOperationException(
                "Check .gitattributes. Git LFS needs a regular file in the working tree.");
        return true;
    }

    public async Task<List<string>> ReadAsync(
        string repositoryPath,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var path = Path.Combine(repositoryPath, ".gitattributes");
        if (CheckAttributesFile(path)) await ReadLinesAsync(path, cancellationToken).ConfigureAwait(false);
        if (lookup != null && _patterns.Count < MaximumPatterns) lookup.Found = _seen.Contains(lookup.Pattern);
        return _patterns;
    }

    private async Task ReadLinesAsync(string path, CancellationToken cancellationToken)
    {
        var buffer = ArrayPool<char>.Shared.Rent(BufferSize);
        StringBuilder? pending = null;
        try
        {
            await using var stream = new FileStream(
                path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete,
                BufferSize, FileOptions.Asynchronous);
            using var reader = new StreamReader(stream);
            var carry = 0;
            var comment = false;
            int read;
            while (NeedsMore &&
                   (read = await reader.ReadAsync(
                       buffer.AsMemory(carry, BufferSize - carry), cancellationToken).ConfigureAwait(false)) > 0)
            {
                var remaining = buffer.AsSpan(0, carry + read);
                carry = 0;
                while (NeedsMore)
                {
                    var newline = remaining.IndexOf('\n');
                    if (newline < 0) break;
                    if (!comment) ProcessSegment(remaining[..newline], ref pending);
                    comment = false;
                    cancellationToken.ThrowIfCancellationRequested();
                    remaining = remaining[(newline + 1)..];
                }
                if (remaining.IsEmpty || !NeedsMore || comment) continue;
                if (pending == null) remaining = remaining.TrimStart();
                if (pending == null && remaining.StartsWith("#"))
                {
                    comment = true;
                    continue;
                }
                // Keep an ordinary split line in the rented buffer. Only a
                // non-comment line spanning a full buffer needs more space.
                if (remaining.Length == BufferSize)
                {
                    pending ??= new StringBuilder(remaining.Length + 128);
                    pending.Append(remaining);
                }
                else
                {
                    carry = remaining.Length;
                    remaining.CopyTo(buffer);
                }
            }
            if (NeedsMore && (carry > 0 || pending != null))
                ProcessSegment(buffer.AsSpan(0, carry), ref pending);
        }
        finally
        {
            ArrayPool<char>.Shared.Return(buffer);
        }
    }

    private void ProcessSegment(ReadOnlySpan<char> segment, ref StringBuilder? pending)
    {
        if (pending == null)
        {
            ProcessLine(segment);
            return;
        }
        pending.Append(segment);
        ProcessLine(pending.ToString());
        pending = null;
    }

    private void ProcessLine(ReadOnlySpan<char> raw)
    {
        // Most attribute lines have no LFS filter. Still parse positive matches as tokens.
        if (!raw.Contains("filter=lfs", StringComparison.Ordinal)) return;
        var line = raw.Trim();
        if (line.IsEmpty || line[0] == '#') return;
        var separator = FindPatternEnd(line);
        if (separator <= 0 || !HasLfsFilter(line[separator..].TrimStart())) return;
        var rawPattern = line[..separator];
        if (_patterns.Count == MaximumPatterns)
        {
            // Keep checking the requested edit without collecting another page.
            if (lookup != null && Matches(rawPattern, lookup.Pattern)) lookup.Found = true;
            return;
        }
        var pattern = DecodePattern(rawPattern);
        if (_seen.Add(pattern)) _patterns.Add(pattern);
        if (_patterns.Count == MaximumPatterns && lookup != null)
            lookup.Found = _seen.Contains(lookup.Pattern);
    }

    private static bool Matches(ReadOnlySpan<char> raw, string expected) =>
        raw.Contains('\\') || raw.Contains("[[:space:]]", StringComparison.Ordinal)
            ? DecodePattern(raw) == expected
            : raw.Length >= 2 && raw[0] == '"' && raw[^1] == '"'
                ? raw[1..^1].SequenceEqual(expected)
                : raw.SequenceEqual(expected);

    private static int FindPatternEnd(ReadOnlySpan<char> line)
    {
        var quoted = false;
        var escaped = false;
        for (var index = 0; index < line.Length; index++)
        {
            var character = line[index];
            if (escaped) escaped = false;
            else if (character == '\\') escaped = true;
            else if (character == '"') quoted = !quoted;
            else if (!quoted && char.IsWhiteSpace(character)) return index;
        }
        return -1;
    }

    private static bool HasLfsFilter(ReadOnlySpan<char> attributes)
    {
        while (!attributes.IsEmpty)
        {
            var end = attributes.IndexOfAny(' ', '\t');
            var attribute = end < 0 ? attributes : attributes[..end];
            if (attribute.Equals("filter=lfs", StringComparison.Ordinal)) return true;
            if (end < 0) return false;
            attributes = attributes[(end + 1)..].TrimStart();
        }
        return false;
    }

    private static string DecodePattern(ReadOnlySpan<char> pattern)
    {
        if (pattern.Length >= 2 && pattern[0] == '"' && pattern[^1] == '"')
        {
            pattern = pattern[1..^1];
        }
        var escape = pattern.IndexOf('\\');
        if (escape < 0) return DecodeLfsWhitespace(pattern.ToString());
        var result = new StringBuilder(pattern.Length).Append(pattern[..escape]);
        for (var index = escape; index < pattern.Length; index++)
        {
            var character = pattern[index];
            if (character == '\\' && index + 1 < pattern.Length)
            {
                character = pattern[++index] switch
                {
                    'n' => '\n', 'r' => '\r', 't' => '\t', var value => value,
                };
            }
            result.Append(character);
        }
        return DecodeLfsWhitespace(result.ToString());
    }

    private static string DecodeLfsWhitespace(string pattern) =>
        pattern.Replace("[[:space:]]", " ", StringComparison.Ordinal);
}
