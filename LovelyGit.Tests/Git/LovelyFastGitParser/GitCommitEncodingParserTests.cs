using System.Text;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

namespace LovelyGit.Tests.Git.LovelyFastGitParser;

public sealed class GitCommitEncodingParserTests
{
    private static readonly GitObjectId CommitId = GitObjectId.Parse(new string('a', 40));

    [Theory]
    [InlineData("ISO-8859-1")]
    [InlineData("iso8859-1")]
    [InlineData("LATIN1")]
    [InlineData("latin-1")]
    public void ParseCommit_DecodesDeclaredLatin1SubjectAndBody(string encodingName)
    {
        var data = CommitBytes(
            encodingName,
            Encoding.Latin1.GetBytes("Café résumé\n\nCrème brûlée\n"));

        var commit = GitObjectParsers.ParseCommit(CommitId, data);

        Assert.Equal("Café résumé", commit.Subject);
        Assert.Equal("Café résumé\n\nCrème brûlée\n", commit.Body);
    }

    [Fact]
    public void ParseCommit_DecodesSubjectWhenTheCallerSkipsTheBody()
    {
        var data = CommitBytes(
            "ISO-8859-1",
            Encoding.Latin1.GetBytes("Déjà vu\n\nIgnored body\n"));

        var commit = GitObjectParsers.ParseCommit(
            CommitId,
            data,
            includeBody: false,
            includeDisplayText: true);

        Assert.Equal("Déjà vu", commit.Subject);
        Assert.Empty(commit.Body);
    }

    [Fact]
    public void ParseCommit_FallsBackToUtf8ForAnUnknownDeclaration()
    {
        var data = CommitBytes(
            "unsupported-encoding",
            Encoding.UTF8.GetBytes("Safe UTF-8 ✓\n"));

        var commit = GitObjectParsers.ParseCommit(CommitId, data);

        Assert.Equal("Safe UTF-8 ✓", commit.Subject);
        Assert.Equal("Safe UTF-8 ✓\n", commit.Body);
    }

    [Fact]
    public void ParseCommit_RecognizesAnEncodingAtTheStartOfTheHeader()
    {
        var header = Encoding.ASCII.GetBytes(
            "encoding ISO-8859-1\n" +
            $"tree {new string('b', 40)}\n\n");
        var body = Encoding.Latin1.GetBytes("Café\n");
        var data = new byte[header.Length + body.Length];
        header.CopyTo(data, 0);
        body.CopyTo(data, header.Length);

        var commit = GitObjectParsers.ParseCommit(CommitId, data);

        Assert.Equal("Café", commit.Subject);
    }

    private static byte[] CommitBytes(string encodingName, byte[] body)
    {
        var header = Encoding.ASCII.GetBytes(
            $"tree {new string('b', 40)}\n" +
            "author Encoding Test <encoding@example.test> 1 +0000\n" +
            "committer Encoding Test <encoding@example.test> 1 +0000\n" +
            $"encoding {encodingName}\n\n");
        var data = new byte[header.Length + body.Length];
        header.CopyTo(data, 0);
        body.CopyTo(data, header.Length);
        return data;
    }
}
