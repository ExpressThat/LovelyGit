namespace ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Refs;

internal static class GitLooseRefReader
{
    public static bool TryReadObjectId(
        string path,
        GitObjectFormat objectFormat,
        out GitObjectId id)
    {
        try
        {
            using var handle = File.OpenHandle(path, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete, FileOptions.SequentialScan);
            Span<byte> buffer = stackalloc byte[128];
            var length = RandomAccess.Read(handle, buffer, 0);
            if (length == buffer.Length && RandomAccess.GetLength(handle) > length)
                return ReadPaddedId(handle, objectFormat, out id);

            return GitObjectId.TryParseAscii(
                TrimAsciiWhitespace(buffer[..length]), objectFormat, out id);
        }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException)
        {
            // Git may remove a loose ref after enumeration during pack-refs.
            id = default;
            return false;
        }
    }

    private static bool ReadPaddedId(
        Microsoft.Win32.SafeHandles.SafeFileHandle handle,
        GitObjectFormat format,
        out GitObjectId id)
    {
        // Keep the original handle so a rename cannot switch files mid-read.
        using var stream = new FileStream(handle, FileAccess.Read, bufferSize: 1);
        stream.Position = 0;
        using var reader = new StreamReader(stream);
        Span<char> chunk = stackalloc char[4096];
        Span<char> target = stackalloc char[GitObjectId.GetTextLength(format)];
        var written = 0;
        int count;
        while ((count = reader.Read(chunk)) != 0)
        {
            ReadOnlySpan<char> part = chunk[..count];
            if (written == 0) part = part.TrimStart();
            var take = Math.Min(part.Length, target.Length - written);
            part[..take].CopyTo(target[written..]);
            written += take;
            if (!part[take..].IsWhiteSpace())
            {
                id = default;
                return false;
            }
        }
        return GitObjectId.TryParse(target[..written], format, out id);
    }

    private static ReadOnlySpan<byte> TrimAsciiWhitespace(ReadOnlySpan<byte> value)
    {
        var start = 0;
        while (start < value.Length && IsAsciiWhitespace(value[start])) start++;
        var end = value.Length;
        while (end > start && IsAsciiWhitespace(value[end - 1])) end--;
        return value[start..end];
    }

    private static bool IsAsciiWhitespace(byte value) =>
        value is (byte)' ' or (byte)'\t' or (byte)'\r' or (byte)'\n' or 0x0b or 0x0c;
}
