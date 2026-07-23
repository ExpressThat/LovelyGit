using System.Diagnostics;
using ExpressThat.LovelyGit.Services.Git.CommitGraph.Details;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using Xunit.Abstractions;

namespace LovelyGit.Tests.Git.CommitGraph;

[Collection(PerformanceTestCollection.Name)]
public sealed class ExactRenameMatcherPerformanceTests(ITestOutputHelper output)
{
    private const int FileCount = 10_000;

    [Fact]
    public void Match_TenThousandExactRenamesHasBoundedLatencyAndAllocation()
    {
        var deleted = BuildFiles("old");
        var added = BuildFiles("new");
        _ = ExactRenameMatcher.Match(deleted, added, CancellationToken.None);

        var allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
        var startedAt = Stopwatch.GetTimestamp();
        var matches = ExactRenameMatcher.Match(deleted, added, CancellationToken.None);
        var elapsed = Stopwatch.GetElapsedTime(startedAt);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;

        output.WriteLine(
            $"{FileCount:N0} exact renames: {elapsed.TotalMilliseconds:N1} ms; " +
            $"{allocated:N0} bytes");
        Assert.Equal(FileCount, matches.Count);
        Assert.True(elapsed < TimeSpan.FromMilliseconds(250), $"Matching took {elapsed}.");
        Assert.True(allocated < 6_000_000, $"Matching allocated {allocated:N0} bytes.");
    }

    private static GitTreeFile[] BuildFiles(string directory)
    {
        var files = new GitTreeFile[FileCount];
        for (var index = 0; index < files.Length; index++)
        {
            var id = GitObjectId.Parse(index.ToString("x40"));
            files[index] = new GitTreeFile($"{directory}/{index:D5}.txt", id, "100644");
        }

        return files;
    }
}
