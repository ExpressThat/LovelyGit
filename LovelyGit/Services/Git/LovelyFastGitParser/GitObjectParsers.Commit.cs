using System.Runtime.CompilerServices;
using System.Text;

namespace ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

internal static partial class GitObjectParsers
{
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public static GitCommit ParseCommit(
        GitObjectId id,
        ReadOnlySpan<byte> data,
        bool includeBody = true,
        bool includeDisplayText = true)
    {
        var bodyStart = FindBodyStart(data);
        var header = bodyStart >= 0 ? data[..(bodyStart - 2)] : data;
        var body = bodyStart >= 0 ? data[bodyStart..] : ReadOnlySpan<byte>.Empty;
        var commit = ParseCommitHeaders(
            id,
            header,
            includeBody,
            includeDisplayText,
            out var messageEncodingKind);

        if (messageEncodingKind == 0)
        {
            if (includeDisplayText)
            {
                commit.Subject = ParseSubject(body);
            }

            if (includeBody && body.Length > 0)
            {
                commit.Body = Encoding.UTF8.GetString(body);
            }

            return commit;
        }

        var messageEncoding = messageEncodingKind == 1
            ? Encoding.Latin1
            : Encoding.UTF8;
        if (includeDisplayText)
        {
            commit.Subject = ParseSubject(body, messageEncoding);
        }

        if (includeBody && body.Length > 0)
        {
            commit.Body = messageEncoding.GetString(body);
        }

        return commit;
    }

    private static int FindBodyStart(ReadOnlySpan<byte> data)
    {
        for (var i = 1; i < data.Length; i++)
        {
            if (data[i - 1] == (byte)'\n' && data[i] == (byte)'\n')
            {
                return i + 1;
            }
        }

        return -1;
    }

    private static GitObjectId ParseObjectId(ReadOnlySpan<byte> value, GitObjectFormat objectFormat)
    {
        value = TrimAscii(value);
        return GitObjectId.ParseAscii(value, objectFormat);
    }

    private static long ApplySignature(
        GitCommit commit,
        ReadOnlySpan<byte> value,
        bool includeName,
        bool includeEmail)
    {
        value = TrimAscii(value);
        var emailStart = value.LastIndexOf((byte)'<');
        var emailEnd = value.LastIndexOf((byte)'>');
        if (emailStart < 0 || emailEnd <= emailStart)
        {
            if (includeName)
            {
                commit.AuthorName = Encoding.UTF8.GetString(value);
            }

            return 0;
        }

        if (includeName)
        {
            commit.AuthorName = Encoding.UTF8.GetString(TrimAscii(value[..emailStart]));
        }

        if (includeEmail)
        {
            commit.AuthorEmail = Encoding.UTF8.GetString(TrimAscii(value[(emailStart + 1)..emailEnd]));
        }

        return ParseLeadingInt64(TrimAscii(value[(emailEnd + 1)..]));
    }

    private static long ParseLeadingInt64(ReadOnlySpan<byte> value)
    {
        long result = 0;
        var sign = 1;
        var index = 0;
        if (value.Length > 0 && value[0] == (byte)'-')
        {
            sign = -1;
            index = 1;
        }

        for (; index < value.Length; index++)
        {
            var current = value[index];
            if (current < (byte)'0' || current > (byte)'9')
            {
                break;
            }

            result = (result * 10) + current - (byte)'0';
        }

        return result * sign;
    }

    private static ReadOnlySpan<byte> TrimLeadingBlankLines(ReadOnlySpan<byte> value)
    {
        while (value.Length > 0 && (value[0] == (byte)'\n' || value[0] == (byte)'\r'))
        {
            value = value[1..];
        }

        return value;
    }

    private static ReadOnlySpan<byte> TrimAscii(ReadOnlySpan<byte> value)
    {
        while (value.Length > 0 && value[0] <= (byte)' ')
        {
            value = value[1..];
        }

        while (value.Length > 0 && value[^1] <= (byte)' ')
        {
            value = value[..^1];
        }

        return value;
    }

    private static ReadOnlySpan<byte> TrimTrailingCarriageReturn(ReadOnlySpan<byte> value)
    {
        return value.Length > 0 && value[^1] == (byte)'\r' ? value[..^1] : value;
    }

    private static ByteLineEnumerator EnumerateByteLines(ReadOnlySpan<byte> text)
    {
        return new ByteLineEnumerator(text);
    }
}
