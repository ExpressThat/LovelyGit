using System.Diagnostics;
using ExpressThat.LovelyGit.Services.Git.CommitGraph;
using ExpressThat.LovelyGit.Services.Git.CommitGraph.Models;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using LovelyGit.Tests.Git.WorkingTree;
using Xunit.Abstractions;

namespace LovelyGit.Tests.Git.CommitGraph;

[Collection(PerformanceTestCollection.Name)]
public sealed class CommitDetailsCachePerformanceTests(ITestOutputHelper output)
{
    [Fact]
    public async Task RepeatedCacheHitsDoNotFormatRepositoryAndHashKeys()
    {
        using var root = TemporaryDirectory.Create("lovelygit-details-hits-");
        var hash = InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(root.Path));
        var id = Guid.NewGuid();
        var commit = GitObjectId.Parse(hash);
        var expected = new CommitDetailsResponse { Hash = hash, Subject = "Initial" };
        var cached = Task.FromResult<CommitDetailsResponse?>(expected);
        var service = new CommitDetailsService((_, _, _) => cached,
            (_, _, _, _) => throw new InvalidOperationException("Unexpected write"), true);
        Task<CommitDetailsResponse> Read() => service.GetCommitDetailsAsync(id, root.Path, commit, 0, default);
        Assert.Same(expected, await Read());
        const int count = 4096;
        var matches = 0;
        var start = Stopwatch.GetTimestamp();
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var index = 0; index < count; index++)
        {
            var request = Read();
            if (request.IsCompletedSuccessfully && ReferenceEquals(expected, await request)) matches++;
        }
        var bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        var elapsed = Stopwatch.GetElapsedTime(start);
        output.WriteLine($"CacheHitBytes={bytes / count}, TotalMs={elapsed.TotalMilliseconds:F2}");
        Assert.Equal(count, matches);
        Assert.True(bytes < count * 600L, $"Cache hit allocated {bytes / count} bytes.");
    }
}
