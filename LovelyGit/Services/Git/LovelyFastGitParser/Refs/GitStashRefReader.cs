using System.Buffers;
using System.Security.Cryptography;

namespace ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Refs;

// The graph only needs the second field of each reflog entry. Do not decode
// the author or message, which can be much larger than the hash pair.
internal static class GitStashRefReader
{
    private const int BlockSize = 64 * 1024;

    public static async Task<string?> LoadAsync(
        string gitDirectory,
        GitObjectFormat format,
        Dictionary<string, GitRawRef> refs,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var path = Path.Combine(gitDirectory, "logs", "refs", "stash");
        if (!File.Exists(path)) return null;

        var targets = new List<GitObjectId>();
        string digest;
        try
        {
            digest = await ReadTargetsAsync(path, format, targets, token).ConfigureAwait(false);
        }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException)
        {
            // The last stash may have been dropped since discovery.
            return null;
        }

        token.ThrowIfCancellationRequested();
        if (targets.Count == 0) return digest;
        refs.EnsureCapacity(checked(refs.Count + targets.Count));
        for (var index = 0; index < targets.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var name = index == 0 ? "refs/stash" : $"refs/stash@{{{index}}}";
            // An explicit loose or packed stash tip takes precedence.
            refs.TryAdd(name, new GitRawRef(targets[^(index + 1)], null, RequiresPeeling: false));
        }
        return digest;
    }

    private static async Task<string> ReadTargetsAsync(
        string path, GitObjectFormat format, List<GitObjectId> targets, CancellationToken token)
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete, bufferSize: 1,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        var remaining = stream.Length;
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = ArrayPool<byte>.Shared.Rent(BlockSize);
        try
        {
            var reader = new TargetReader(format, targets);
            // Bound the read to the opening length even if a writer appends.
            while (remaining > 0)
            {
                var count = (int)Math.Min(remaining, BlockSize);
                await stream.ReadExactlyAsync(buffer.AsMemory(0, count), token).ConfigureAwait(false);
                hash.AppendData(buffer.AsSpan(0, count));
                reader.Append(buffer.AsSpan(0, count), token);
                remaining -= count;
            }
            return Convert.ToHexString(hash.GetHashAndReset());
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    private enum Field { Previous, Target, Message }

    private sealed class TargetReader(GitObjectFormat format, List<GitObjectId> targets)
    {
        private readonly int _width = GitObjectId.GetTextLength(format);
        private byte[]? _partial;
        private int _saved;
        private Field _field;

        public void Append(ReadOnlySpan<byte> bytes, CancellationToken token)
        {
            while (!bytes.IsEmpty)
            {
                token.ThrowIfCancellationRequested();
                var end = bytes.IndexOfAny((byte)'\n', (byte)'\r');
                if (_field != Field.Message) ParseFields(end < 0 ? bytes : bytes[..end]);
                if (end < 0) return;
                _field = Field.Previous;
                _saved = 0;
                bytes = bytes[(end + 1)..];
            }
        }

        private void ParseFields(ReadOnlySpan<byte> segment)
        {
            if (_field == Field.Previous)
            {
                var space = segment.IndexOf((byte)' ');
                if (space < 0) return;
                _field = Field.Target;
                segment = segment[(space + 1)..];
            }

            var end = segment.IndexOf((byte)' ');
            var part = end < 0 ? segment : segment[..end];
            if (_saved + part.Length > _width)
            {
                _field = Field.Message;
                return;
            }
            if (_saved != 0 || end < 0)
            {
                // The only state carried across blocks is one split object ID.
                _partial ??= new byte[_width];
                part.CopyTo(_partial.AsSpan(_saved));
                _saved += part.Length;
                if (end < 0) return;
                part = _partial.AsSpan(0, _saved);
            }

            if (GitObjectId.TryParseAscii(part, format, out var target)) targets.Add(target);
            _field = Field.Message;
        }
    }
}
