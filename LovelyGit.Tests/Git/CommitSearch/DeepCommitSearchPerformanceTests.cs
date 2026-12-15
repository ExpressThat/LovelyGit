using System.Diagnostics;
using ExpressThat.LovelyGit.Services.Git.CommitSearch;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using LovelyGit.Tests.Git.Branches;
using Xunit.Abstractions;

namespace LovelyGit.Tests.Git.CommitSearch;

[Collection(PerformanceTestCollection.Name)]
public sealed class DeepCommitSearchPerformanceTests(ITestOutputHelper output)
{
    [Fact]
    public async Task ExpandingFromFiftyToOneHundredDoesNotRebuildTheRepository()
    {
        var directory = CommitSearchServiceSessionTests.CopyHistory("lovelygit-search-expand-");
        try
        {
            var root = directory.FullName;
            string head;
            using (var repository = await LovelyGitRepository.OpenAsync(root, default))
                head = repository.HeadTarget!.Value.Value;
            PackedRefFixture.AddBranches(root, head, 4000);
            using var service = new CommitSearchService();
            var id = Guid.NewGuid();
            Task<CommitSearchResponse> Search(int limit, bool deep) =>
                service.SearchAsync(id, root, "", "LovelyGit Test", "", null, null, limit, deep);

            var first = await Search(50, false);
            Assert.True(first.IsPartial);
            Assert.Equal(64, first.ScannedCommitCount);
            Assert.Equal(64, first.MatchingCommitCount);
            Assert.Equal(50, first.Results.Count);
            Assert.Equal(head, first.Results[0].Hash);
            Assert.Equal(1, service.RetainedSessionCount);

            var before = GC.GetTotalAllocatedBytes(true);
            var started = Stopwatch.GetTimestamp();
            var expanded = await Search(100, true);
            var elapsed = Stopwatch.GetElapsedTime(started);
            var allocated = GC.GetTotalAllocatedBytes(true) - before;
            output.WriteLine($"ExpandSearchMs={elapsed.TotalMilliseconds:F2}, AllocatedBytes={allocated:N0}");
            Assert.False(expanded.IsPartial);
            Assert.Equal(0, service.RetainedSessionCount);
            Assert.Equal(66, expanded.ScannedCommitCount);
            Assert.Equal(66, expanded.MatchingCommitCount);
            Assert.Equal(66, expanded.Results.Count);
            Assert.Equal(first.Results.Select(row => row.Hash), expanded.Results.Take(50).Select(row => row.Hash));
            Assert.Equal(Enumerable.Range(0, 66).Reverse().Select(i => 1_700_000_000L + i),
                expanded.Results.Select(row => row.Date));
            Assert.Equal("commit 0", expanded.Results[^1].Subject);
            Assert.True(allocated < 1_000_000, $"Expanding the search allocated {allocated:N0} bytes.");
        }
        finally
        {
            TemporaryGitDirectory.Delete(directory);
        }
    }
}
