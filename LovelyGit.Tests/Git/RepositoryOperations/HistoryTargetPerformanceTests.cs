using System.Diagnostics;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Refs;
using LovelyGit.Tests.Git.WorkingTree;
using Xunit.Abstractions;

namespace LovelyGit.Tests.Git.RepositoryOperations;

[Collection(PerformanceTestCollection.Name)]
public sealed class HistoryTargetPerformanceTests(ITestOutputHelper output)
{
    [Fact]
    public async Task PreparingMergeAndRebaseReadsOnlyTheSelectedLocalBranch()
    {
        using var root = TemporaryDirectory.Create("lovelygit-history-target-");
        var hash = InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(root.Path));
        PackedRefFixture.AddBranchRemoteTagSets(root.Path, hash, 10_000);
        var resolve = TestCheckout.At(root.Path);
        var calls = 0;
        var service = new GitRepositoryOperationService((name, args, directory, hint, _) =>
        {
            Assert.Equal(root.Path, directory);
            Assert.Equal(calls++ % 2 == 0 ? "merge" : "rebase", args[0]);
            Assert.Equal(hash, args[^1]);
            return Task.FromResult(new GitOperationResult(name, directory, args, "", "", 0, default, default, hint));
        });
        await service.MergeAsync(resolve, "branch-0", default);
        await service.RebaseAsync(resolve, "branch-9999", default);

        var before = GC.GetTotalAllocatedBytes(true);
        var start = Stopwatch.GetTimestamp();
        for (var i = 0; i < 5; i++)
        {
            Assert.True((await service.MergeAsync(resolve, "branch-9999", default)).IsCompleted);
            Assert.True((await service.RebaseAsync(resolve, "branch-9999", default)).IsCompleted);
        }
        var elapsed = Stopwatch.GetElapsedTime(start);
        var bytes = GC.GetTotalAllocatedBytes(true) - before;
        output.WriteLine($"Ten integrations: {elapsed.TotalMilliseconds:F2} ms, {bytes:N0} bytes");
        Assert.Equal(12, calls);
        Assert.True(bytes < 1_000_000, $"Preparing ten integrations allocated {bytes:N0} bytes.");

        var git = Path.Combine(root.Path, ".git");
        before = GC.GetTotalAllocatedBytes(true);
        start = Stopwatch.GetTimestamp();
        var summary = await GitRefSummaryReader.ReadAsync(git, GitObjectFormat.Sha1, 10_000, default);
        elapsed = Stopwatch.GetElapsedTime(start);
        bytes = GC.GetTotalAllocatedBytes(true) - before;
        output.WriteLine($"One summary: {elapsed.TotalMilliseconds:F2} ms, {bytes:N0} bytes");
        Assert.Equal(30_001, summary.Refs.Count);
        Assert.Equal(hash, Assert.Single(summary.Refs, item => item.Name == "branch-9999").Target.Value);
    }
}
