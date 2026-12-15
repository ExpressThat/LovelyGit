using System.Text;

namespace ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

internal static class GitDirectoryPointer
{
    // Allow a full extended Windows path in UTF-8. A pointer is never object data.
    private const int MaximumBytes = 128 * 1024;
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    internal static ValueTask<string> ReadCommonAsync(string admin, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var path = Path.Combine(admin, "commondir");
        return Path.Exists(path)
            ? ReadAsync(path, admin, false, token)
            : ValueTask.FromResult(admin);
    }

    internal static ValueTask<string> ReadMarkerAsync(string path, string checkout, CancellationToken token) =>
        ReadAsync(path, checkout, true, token);

    private static async ValueTask<string> ReadAsync(
        string path, string parent, bool marker, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read,
            FileShare.Read | FileShare.Delete, bufferSize: 1, FileOptions.Asynchronous);
        var length = file.Length;
        if (length > MaximumBytes)
            throw new InvalidDataException("Git directory pointer is too large.");
        var bytes = new byte[(int)length];
        await file.ReadExactlyAsync(bytes, token).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        if (file.Length != length)
            throw new InvalidDataException("Git directory pointer changed while reading.");

        ReadOnlySpan<byte> value = bytes;
        if (marker)
        {
            if (!value.StartsWith("gitdir: "u8))
                throw new InvalidDataException(".git file does not contain a gitdir pointer.");
            value = value["gitdir: "u8.Length..];
        }

        // Only strip the line ending. Spaces can be part of a directory name.
        value = value.TrimEnd("\r\n"u8);
        if (value.ContainsAny((byte)0, (byte)'\n', (byte)'\r'))
            throw new InvalidDataException("Invalid Git directory pointer.");
        var target = StrictUtf8.GetString(value);
        if (string.IsNullOrWhiteSpace(target))
            throw new InvalidDataException("Missing Git directory pointer target.");

        return Path.GetFullPath(target, parent);
    }
}
