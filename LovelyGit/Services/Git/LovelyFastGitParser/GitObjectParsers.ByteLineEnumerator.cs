namespace ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

internal static partial class GitObjectParsers
{
    private ref struct ByteLineEnumerator
    {
        private ReadOnlySpan<byte> _remaining;

        public ByteLineEnumerator(ReadOnlySpan<byte> text)
        {
            Current = default;
            _remaining = text;
        }

        public ReadOnlySpan<byte> Current { get; private set; }

        public ByteLineEnumerator GetEnumerator() => this;

        public bool MoveNext()
        {
            if (_remaining.Length == 0)
            {
                return false;
            }

            var newlineIndex = _remaining.IndexOf((byte)'\n');
            if (newlineIndex < 0)
            {
                Current = _remaining;
                _remaining = default;
                return true;
            }

            Current = _remaining[..newlineIndex];
            _remaining = _remaining[(newlineIndex + 1)..];
            return true;
        }
    }
}
