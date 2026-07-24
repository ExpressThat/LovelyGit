using System.Runtime.CompilerServices;

namespace ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

internal static partial class GitObjectParsers
{
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static GitCommit ParseCommitHeaders(
        GitObjectId id,
        ReadOnlySpan<byte> header,
        bool includeBody,
        bool includeDisplayText,
        out byte messageEncodingKind)
    {
        var commit = new GitCommit
        {
            Hash = id,
        };
        messageEncodingKind = 0;

        foreach (var rawLine in EnumerateByteLines(header))
        {
            var line = TrimTrailingCarriageReturn(rawLine);
            if (line.IsEmpty)
            {
                continue;
            }

            switch (line[0])
            {
                case (byte)'p' when line.StartsWith("parent "u8):
                    commit.AddParentHash(ParseObjectId(
                        line["parent "u8.Length..],
                        id.ObjectFormat));
                    break;
                case (byte)'t' when includeBody && line.StartsWith("tree "u8):
                    commit.TreeHash = ParseObjectId(
                        line["tree "u8.Length..],
                        id.ObjectFormat);
                    break;
                case (byte)'a' when line.StartsWith("author "u8):
                    commit.AuthorUnixSeconds = ApplySignature(
                        commit,
                        line["author "u8.Length..],
                        includeName: includeDisplayText,
                        includeEmail: includeBody);
                    break;
                case (byte)'c' when line.StartsWith("committer "u8):
                    commit.CommitterUnixSeconds = ApplySignature(
                        commit,
                        line["committer "u8.Length..],
                        includeName: false,
                        includeEmail: false);
                    break;
                case (byte)'g' when
                    line.StartsWith("gpgsig "u8) ||
                    line.StartsWith("gpgsig-sha256 "u8):
                    commit.SignatureKind = ClassifySignature(header);
                    break;
                case (byte)'e' when line.StartsWith("encoding "u8):
                    messageEncodingKind = ResolveCommitMessageEncodingKind(
                        TrimAscii(line["encoding "u8.Length..]));
                    break;
            }
        }

        if (commit.CommitterUnixSeconds == 0)
        {
            commit.CommitterUnixSeconds = commit.AuthorUnixSeconds;
        }

        return commit;
    }

    private static GitSignatureKind ClassifySignature(ReadOnlySpan<byte> header)
    {
        if (header.IndexOf("BEGIN SSH SIGNATURE"u8) >= 0)
        {
            return GitSignatureKind.Ssh;
        }

        if (header.IndexOf("BEGIN PGP SIGNATURE"u8) >= 0)
        {
            return GitSignatureKind.OpenPgp;
        }

        if (header.IndexOf("BEGIN SIGNED MESSAGE"u8) >= 0 ||
            header.IndexOf("BEGIN CERTIFICATE"u8) >= 0)
        {
            return GitSignatureKind.X509;
        }

        return GitSignatureKind.Unknown;
    }
}
