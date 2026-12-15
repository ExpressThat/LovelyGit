using System.Buffers;
using System.Text;

namespace ExpressThat.LovelyGit.Services.Git.Cli;

internal static class GitPathspecs
{
    private static readonly Encoding Encoding = Encoding.UTF8;
    private const int BatchSize = 32 * 1024;

    public static IReadOnlyList<string> Normalize(IReadOnlyList<string> paths)
    {
        if (paths.Count == 0)
        {
            throw new InvalidOperationException("At least one file path is required.");
        }

        var unique = new HashSet<string>(StringComparer.Ordinal);
        var normalized = new List<string>(paths.Count);
        foreach (var path in paths)
        {
            var normalizedPath = NormalizeFile(path);
            if (unique.Add(normalizedPath))
            {
                normalized.Add(normalizedPath);
            }
        }

        return normalized;
    }

    public static string NormalizeFile(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || Path.IsPathRooted(path) || path.Contains('\0') ||
            ContainsUnsafeSegment(path))
        {
            throw new InvalidOperationException("Select a repository-relative file path.");
        }

        return path.Replace('\\', '/');
    }

    public static async Task WriteNullTerminatedAsync(
        Stream stream,
        IReadOnlyList<string> paths,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (paths.Count == 0) return;
        var size = paths.Count == 1 ? Encoding.GetMaxByteCount(paths[0].Length) + 1 : BatchSize;
        var buffer = ArrayPool<byte>.Shared.Rent(size);
        try
        {
            var used = 0;
            foreach (var path in paths)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var required = Encoding.GetMaxByteCount(path.Length) + 1;
                if (required > buffer.Length - used)
                {
                    required = Encoding.GetByteCount(path) + 1;
                    if (required > buffer.Length - used && used > 0)
                    {
                        await stream.WriteAsync(buffer.AsMemory(0, used), cancellationToken).ConfigureAwait(false);
                        used = 0;
                    }
                    if (required > buffer.Length)
                    {
                        var larger = ArrayPool<byte>.Shared.Rent(required);
                        ArrayPool<byte>.Shared.Return(buffer);
                        buffer = larger;
                    }
                }

                used += Encoding.GetBytes(path, buffer.AsSpan(used));
                buffer[used++] = 0;
            }

            await stream.WriteAsync(buffer.AsMemory(0, used), cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    private static bool ContainsUnsafeSegment(ReadOnlySpan<char> path)
    {
        while (!path.IsEmpty)
        {
            var separator = path.IndexOfAny('/', '\\');
            var segment = separator < 0 ? path : path[..separator];
            if (segment.IsEmpty || segment.SequenceEqual(".") || segment.SequenceEqual("..") ||
                segment.Equals(".git", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (separator < 0)
            {
                return false;
            }

            path = path[(separator + 1)..];
        }

        return true;
    }
}
