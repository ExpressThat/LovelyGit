namespace ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Refs;

internal static class GitPackedRefDictionaryReader
{
    public static async Task ReadAsync(
        string path,
        GitObjectFormat objectFormat,
        Dictionary<string, GitRawRef> refs,
        int maxTags,
        int tagCount,
        CancellationToken cancellationToken)
    {
        var state = new ParseState(objectFormat, refs, maxTags, tagCount);
        await PooledTextLineReader.ReadAsync(
                path,
                state,
                static (line, parseState) => parseState.ProcessLine(line),
                cancellationToken)
            .ConfigureAwait(false);
    }

    private sealed class ParseState(
        GitObjectFormat objectFormat,
        Dictionary<string, GitRawRef> refs,
        int maxTags,
        int tagCount)
    {
        private readonly int _maxTags = Math.Max(0, maxTags);
        private bool _fullyPeeled;
        private string? _lastRefName;
        private int _tagCount = tagCount;

        public void ProcessLine(ReadOnlySpan<char> rawLine)
        {
            var line = rawLine.Trim();
            if (line.IsEmpty) return;
            if (line[0] == '#')
            {
                _fullyPeeled |= line.Contains("fully-peeled", StringComparison.Ordinal);
                return;
            }
            if (line[0] == '^')
            {
                ApplyPeeledTarget(line[1..]);
                return;
            }

            var spaceIndex = line.IndexOf(' ');
            if (spaceIndex <= 0)
            {
                _lastRefName = null;
                return;
            }

            var name = line[(spaceIndex + 1)..];
            var kind = GitRefReader.GetRefKind(name);
            if (refs.GetAlternateLookup<ReadOnlySpan<char>>().ContainsKey(name) ||
                (kind == GitRefKind.Tag && _tagCount >= _maxTags) ||
                !GitObjectId.TryParse(line[..spaceIndex], objectFormat, out var id))
            {
                _lastRefName = null;
                return;
            }

            if (kind == GitRefKind.Tag) _tagCount++;

            _lastRefName = name.ToString();
            refs.Add(
                _lastRefName,
                new GitRawRef(
                    id,
                    null,
                    RequiresPeeling: kind == GitRefKind.Tag && !_fullyPeeled));
        }

        private void ApplyPeeledTarget(ReadOnlySpan<char> value)
        {
            if (_lastRefName == null ||
                !GitObjectId.TryParse(value, objectFormat, out var peeled)) return;
            var existing = refs[_lastRefName];
            refs[_lastRefName] = existing with
            {
                PeeledTarget = peeled,
                RequiresPeeling = false,
            };
        }
    }
}
