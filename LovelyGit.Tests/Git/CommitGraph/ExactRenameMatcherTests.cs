using ExpressThat.LovelyGit.Services.Git.CommitGraph.Details;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

namespace LovelyGit.Tests.Git.CommitGraph;

public sealed class ExactRenameMatcherTests
{
    [Fact]
    public void Match_PairsOnlyUniqueBlobsWithTheSameMode()
    {
        var shared = Id('a');
        var differentMode = Id('b');
        var deleted = new[]
        {
            File("old.txt", shared),
            File("old-link", differentMode, "120000"),
        };
        var added = new[]
        {
            File("new.txt", shared),
            File("new-link", differentMode),
        };

        var matches = ExactRenameMatcher.Match(deleted, added, CancellationToken.None);

        Assert.Equal([new ExactRenameIndexPair(0, 0)], matches);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Match_DoesNotGuessWhenEitherSideContainsDuplicateBlobs(bool duplicateDeletes)
    {
        var shared = Id('c');
        var deleted = duplicateDeletes
            ? new[] { File("old-a", shared), File("old-b", shared) }
            : new[] { File("old", shared) };
        var added = duplicateDeletes
            ? new[] { File("new", shared) }
            : new[] { File("new-a", shared), File("new-b", shared) };

        Assert.Empty(ExactRenameMatcher.Match(deleted, added, CancellationToken.None));
    }

    [Fact]
    public void Match_HonorsCancellationBeforeAllocatingIndexes()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        Assert.Throws<OperationCanceledException>(() =>
            ExactRenameMatcher.Match(
                [File("old", Id('d'))],
                [File("new", Id('d'))],
                cancellation.Token));
    }

    private static GitTreeFile File(string path, GitObjectId id, string mode = "100644") =>
        new(path, id, mode);

    private static GitObjectId Id(char value) => GitObjectId.Parse(new string(value, 40));
}
