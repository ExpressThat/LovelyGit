using System.Text;

namespace ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Worktrees;

internal static class GitWorktreeMetadata
{
    private const int MaximumBytes = 128 * 1024;
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    public static string? ReadBacklink(string admin, CancellationToken token)
    {
        try
        {
            var target = Read(Path.Combine(admin, "gitdir"), token, admin);
            return target.Length == 0 ? null : Path.TrimEndingDirectorySeparator(Path.GetFullPath(target));
        }
        catch (Exception error) when (IsMetadataError(error))
        {
            // A registration can disappear during a parallel scan. Without a
            // usable backlink we must not invent a path from the admin name.
            return null;
        }
    }

    public static string ReadHead(string admin, bool current, CancellationToken token)
    {
        try
        {
            return Read(Path.Combine(admin, "HEAD"), token, head: true);
        }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException)
        {
            return string.Empty;
        }
        catch (Exception error) when (!current && IsMetadataError(error))
        {
            // Retain the path for duplicate detection and stale action checks.
            return string.Empty;
        }
    }

    public static string? ReadLock(string admin, CancellationToken token)
    {
        var path = Path.Combine(admin, "locked");
        if (!Path.Exists(path)) return null;
        try
        {
            return Read(path, token);
        }
        catch (Exception error) when (IsMetadataError(error))
        {
            // The file's existence protects a portable checkout even when
            // another process owns it or its note is too large to display.
            return "Lock reason unavailable";
        }
    }

    private static bool IsMetadataError(Exception error) =>
        error is IOException or UnauthorizedAccessException or InvalidDataException
            or ArgumentException or NotSupportedException;

    private static string Read(string path, CancellationToken token, string? admin = null, bool head = false)
    {
        token.ThrowIfCancellationRequested();
        using var handle = File.OpenHandle(
            path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete,
            FileOptions.SequentialScan);
        var length = RandomAccess.GetLength(handle);
        if (length > (head ? 4096 : MaximumBytes))
            throw new InvalidDataException("Worktree metadata is too large.");

        Span<byte> buffer = length <= 4096 ? stackalloc byte[(int)length] : new byte[(int)length];
        var offset = 0;
        while (offset < buffer.Length)
        {
            var count = RandomAccess.Read(handle, buffer[offset..], offset);
            if (count == 0) throw new EndOfStreamException();
            offset += count;
        }
        token.ThrowIfCancellationRequested();

        ReadOnlySpan<byte> bytes = buffer;
        if (bytes.StartsWith(Encoding.UTF8.Preamble)) bytes = bytes[3..];
        if (head) return StrictUtf8.GetString(bytes.TrimEnd("\r\n"u8));
        if (admin == null) return StrictUtf8.GetString(bytes.Trim(" \r\n\t"u8)).Trim();

        bytes = bytes.TrimEnd("\r\n"u8);
        if (bytes.ContainsAny((byte)0, (byte)'\n', (byte)'\r')) return string.Empty;
        if (bytes.Length > 4096) return ResolveBacklink(StrictUtf8.GetString(bytes), admin);
        Span<char> chars = stackalloc char[bytes.Length];
        var written = StrictUtf8.GetChars(bytes, chars);
        return ResolveBacklink(chars[..written], admin);
    }

    private static string ResolveBacklink(ReadOnlySpan<char> value, string admin)
    {
        // Accept padding on absolute backlinks, preserving leading spaces in
        // relative folder names. Resolve relative links from their own admin.
        var trimmed = value.TrimStart();
        if (Path.IsPathFullyQualified(trimmed)) value = trimmed;
        if (!Path.GetFileName(value).Equals(".git", PrimaryWorktreePath.PathComparison))
            return string.Empty;
        if (Path.IsPathFullyQualified(value))
            return Path.GetDirectoryName(value).ToString();
        var resolved = Path.GetFullPath(value.ToString(), Path.GetFullPath(admin));
        return Path.GetDirectoryName(resolved) ?? string.Empty;
    }
}
