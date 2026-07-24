using System.Text;

namespace ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

internal static partial class GitObjectParsers
{
    private static byte ResolveCommitMessageEncodingKind(ReadOnlySpan<byte> name) =>
        IsLatin1Name(name) ? (byte)1 : (byte)2;

    private static string ParseSubject(ReadOnlySpan<byte> body)
    {
        body = TrimLeadingBlankLines(body);
        var newline = body.IndexOf((byte)'\n');
        var subject = newline >= 0 ? TrimTrailingCarriageReturn(body[..newline]) : body;
        return subject.Length == 0 ? string.Empty : Encoding.UTF8.GetString(subject);
    }

    private static string ParseSubject(ReadOnlySpan<byte> body, Encoding encoding)
    {
        var subject = GetSubjectBytes(body);
        return subject.Length == 0 ? string.Empty : encoding.GetString(subject);
    }

    private static ReadOnlySpan<byte> GetSubjectBytes(ReadOnlySpan<byte> body)
    {
        body = TrimLeadingBlankLines(body);
        var newline = body.IndexOf((byte)'\n');
        return newline >= 0 ? TrimTrailingCarriageReturn(body[..newline]) : body;
    }

    private static bool IsLatin1Name(ReadOnlySpan<byte> value) =>
        EqualsAsciiIgnoreCase(value, "ISO-8859-1"u8) ||
        EqualsAsciiIgnoreCase(value, "ISO8859-1"u8) ||
        EqualsAsciiIgnoreCase(value, "latin1"u8) ||
        EqualsAsciiIgnoreCase(value, "latin-1"u8);

    private static bool EqualsAsciiIgnoreCase(
        ReadOnlySpan<byte> value,
        ReadOnlySpan<byte> expected)
    {
        if (value.Length != expected.Length)
        {
            return false;
        }

        for (var index = 0; index < value.Length; index++)
        {
            var actualByte = ToLowerAscii(value[index]);
            var expectedByte = ToLowerAscii(expected[index]);
            if (actualByte != expectedByte)
            {
                return false;
            }
        }

        return true;
    }

    private static byte ToLowerAscii(byte value) =>
        value is >= (byte)'A' and <= (byte)'Z'
            ? (byte)(value + ((byte)'a' - (byte)'A'))
            : value;
}
