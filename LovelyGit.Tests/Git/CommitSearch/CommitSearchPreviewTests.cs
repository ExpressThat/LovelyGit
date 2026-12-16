using ExpressThat.LovelyGit.Services.Git.CommitSearch;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

namespace LovelyGit.Tests.Git.CommitSearch;

public sealed class CommitSearchPreviewTests
{
    [Theory]
    [InlineData("", "", "Subject")]
    [InlineData(" \r\n  ", "", "Subject")]
    [InlineData("  Short note  ", "", "Short note")]
    [InlineData("  First\t\r\n note  ", "NoTe", "First note")]
    [InlineData("Other text", "missing", "Subject")]
    public void PreviewUsesTheSubjectWhenNoBodyExcerptIsAvailable(string body, string query, string expected)
    {
        var commit = Example(body);
        commit.AddRefs(Enumerable.Range(1, 6).Select(i => new GitCommitRef($"v{i}", GitRefKind.Tag)));
        var row = NativeCommitSearchReader.ToResult(commit, query);
        Assert.Equal(expected, row.Preview);
        Assert.Equal(["v1", "v2", "v3", "v4"], row.Refs);
    }

    [Fact]
    public void TruncatingBothEndsNeverLeavesHalfAnEmoji()
    {
        var body = "💡" + new string('a', 59) + "match" + new string('b', 114) + "💡";
        var row = NativeCommitSearchReader.ToResult(Example(body), "match");
        Assert.Equal("…" + new string('a', 59) + "match" + new string('b', 114) + "…", row.Preview);
        Assert.Empty(row.Refs);
    }

    private static GitCommit Example(string body) => new()
    {
        Hash = GitObjectId.Parse(new string('b', 40)),
        Subject = " Subject ",
        Body = body,
    };
}
