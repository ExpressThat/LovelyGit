using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

namespace ExpressThat.LovelyGit.Services.Git.WorkingTree;

internal static class GitIgnoreConfigValueReader
{
    internal readonly record struct CoreSettings(string? ExcludesFile, bool? IgnoreCase);

    public static async Task<CoreSettings> ReadAsync(
        string path,
        CancellationToken cancellationToken)
    {
        if (!File.Exists(path)) return default;
        var state = new ParseState();
        await PooledTextLineReader.ReadAsync(
                path,
                state,
                static (line, parseState) => parseState.ProcessLine(line),
                cancellationToken)
            .ConfigureAwait(false);
        return new CoreSettings(state.ExcludesFile, state.IgnoreCase);
    }

    private sealed class ParseState
    {
        private bool _inSection;
        public string? ExcludesFile { get; private set; }
        public bool? IgnoreCase { get; private set; }

        public void ProcessLine(ReadOnlySpan<char> rawLine)
        {
            var line = rawLine.Trim();
            if (line.IsEmpty || line[0] is '#' or ';') return;
            if (line[0] == '[' && line[^1] == ']')
            {
                _inSection = line[1..^1].Trim().Trim('"')
                    .Equals("core", StringComparison.OrdinalIgnoreCase);
                return;
            }
            if (!_inSection) return;
            var separator = line.IndexOf('=');
            if (separator == 0) return;
            var key = separator < 0 ? line : line[..separator].Trim();
            var value = separator < 0 ? "true".AsSpan() : line[(separator + 1)..].Trim().Trim('"');
            if (key.Equals("excludesfile", StringComparison.OrdinalIgnoreCase))
            {
                ExcludesFile = value.ToString();
            }
            else if (key.Equals("ignorecase", StringComparison.OrdinalIgnoreCase))
            {
                IgnoreCase = value.Equals("true", StringComparison.OrdinalIgnoreCase)
                    || value.Equals("yes", StringComparison.OrdinalIgnoreCase)
                    || value.Equals("on", StringComparison.OrdinalIgnoreCase)
                    || value.SequenceEqual("1");
            }
        }
    }
}
