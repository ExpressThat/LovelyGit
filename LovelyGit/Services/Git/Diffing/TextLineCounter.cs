namespace ExpressThat.LovelyGit.Services.Git.Diffing;

internal static class TextLineCounter
{
    public static int Count(ReadOnlySpan<char> text)
    {
        if (text.IsEmpty) return 0;

        var count = 1;
        foreach (var character in text)
        {
            if (character == '\n') count++;
        }

        return text[^1] == '\n' ? count - 1 : count;
    }

    public static int Count(ReadOnlySpan<byte> bytes)
    {
        if (bytes.IsEmpty) return 0;

        var count = 1;
        foreach (var value in bytes)
        {
            if (value == (byte)'\n') count++;
        }

        return bytes[^1] == (byte)'\n' ? count - 1 : count;
    }
}
