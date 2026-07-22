using ExpressThat.LovelyGit.Services.Git.CommitSearch;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

namespace LovelyGit.Tests.Git.CommitSearch;

public sealed class NativeCommitSearchSeenSetTests
{
    [Fact]
    public void Add_DeduplicatesExactSha1IdsAcrossGrowth()
    {
        var seen = new NativeCommitSearchSeenSet(GitObjectFormat.Sha1);

        for (var index = 0; index < 2_500; index++)
        {
            Assert.True(seen.Add(Id(index, GitObjectFormat.Sha1)));
        }

        Assert.Equal(2_500, seen.Count);
        Assert.False(seen.Add(Id(0, GitObjectFormat.Sha1)));
        Assert.False(seen.Add(Id(1_024, GitObjectFormat.Sha1)));
        Assert.False(seen.Add(Id(2_499, GitObjectFormat.Sha1)));
        Assert.InRange(seen.CapacityBytes, 1, 180_000);
    }

    [Fact]
    public void Add_PreservesEverySha256ByteAndRejectsMixedFormats()
    {
        var seen = new NativeCommitSearchSeenSet(GitObjectFormat.Sha256);
        var original = GitObjectId.Parse(
            "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef");
        var differentTail = GitObjectId.Parse(
            "0123456789abcdef0123456789abcdef0123456789abcdef1123456789abcdef");

        Assert.True(seen.Add(original));
        Assert.False(seen.Add(original));
        Assert.True(seen.Add(differentTail));
        Assert.Throws<ArgumentException>(() => seen.Add(Id(1, GitObjectFormat.Sha1)));
    }

    private static GitObjectId Id(int value, GitObjectFormat format) =>
        GitObjectId.Parse(value.ToString($"x{GitObjectId.GetTextLength(format)}"), format);
}
