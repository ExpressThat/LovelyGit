using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Refs;
using LovelyGit.Tests.Git.WorkingTree;

namespace LovelyGit.Tests.Git.LovelyFastGitParser;

public sealed class GitStashReviewTests
{
    [Theory]
    [InlineData(40, 8191)]
    [InlineData(40, 8192)]
    [InlineData(40, 8193)]
    [InlineData(64, 16384)]
    [InlineData(64, 16385)]
    [InlineData(64, 27000)]
    public void ReverseLookupHandlesExactBlockBoundariesAndLongMessages(int digits, int newestBytes)
    {
        using var folder = TemporaryDirectory.Create("lovelygit-stash-block-");
        var path = Directory.CreateDirectory(Path.Combine(folder.Path, "logs", "refs"));
        var oldest = GitObjectId.Parse(new string('a', digits));
        var middle = GitObjectId.Parse(new string('b', digits));
        var newest = GitObjectId.Parse(new string('c', digits));
        var start = Header(middle, newest);
        var last = start + new string('x', newestBytes - start.Length - 1) + "\n";
        File.WriteAllText(Path.Combine(path.FullName, "stash"),
            Header(oldest, oldest) + "版\n" + Header(oldest, middle) + "快照\r\n" + last);

        Assert.True(GitStashReview.Matches(folder.Path, 0, newest, CancellationToken.None));
        Assert.True(GitStashReview.Matches(folder.Path, 1, middle, CancellationToken.None));
        Assert.True(GitStashReview.Matches(folder.Path, 2, oldest, CancellationToken.None));
        Assert.False(GitStashReview.Matches(folder.Path, 3, oldest, CancellationToken.None));
        Assert.False(GitStashReview.Matches(folder.Path, 1, newest, CancellationToken.None));
    }

    [Theory]
    [InlineData("incomplete")]
    [InlineData("malformed\n")]
    [InlineData("\n")]
    [InlineData("invalid-time")]
    public void UncertainReflogNumberingBlocksMutation(string suffix)
    {
        using var folder = TemporaryDirectory.Create("lovelygit-stash-incomplete-");
        var path = Directory.CreateDirectory(Path.Combine(folder.Path, "logs", "refs"));
        var id = GitObjectId.Parse(new string('a', 40));
        var line = Header(id, id);
        if (suffix == "invalid-time") suffix = line.Replace("1700000000", "invalid") + "\n";
        if (suffix == "incomplete") suffix = line + "no newline yet";
        File.WriteAllText(Path.Combine(path.FullName, "stash"), line + "saved\n" + suffix);

        Assert.False(GitStashReview.Matches(folder.Path, 0, id, CancellationToken.None));
        Assert.False(GitStashReview.Matches(folder.Path, 1, id, CancellationToken.None));
    }

    private static string Header(GitObjectId previous, GitObjectId target) =>
        $"{previous} {target} Example <user@example.invalid> 1700000000 -0130\t";
}
