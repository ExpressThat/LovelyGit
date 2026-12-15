using System.Diagnostics;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using Xunit.Abstractions;

namespace LovelyGit.Tests.Git.WorkingTree;

[Collection(PerformanceTestCollection.Name)]
public sealed class ConflictExternalMergeToolPerformanceTests(
    ConflictRepositoryFixture fixture,
    ITestOutputHelper output) : IClassFixture<ConflictRepositoryFixture>
{
    [Fact]
    public async Task OpenAsync_PreflightDoesNotScaleWithUnrelatedRefs()
    {
        using var repository = fixture.CreateCopy();
        PackedRefFixture.AddBranches(repository.Path, await repository.GetHeadHashAsync(), 1_500);
        var service = new ConflictExternalMergeToolService(new FailedTool(), repository.Git);
        GC.Collect();
        var allocatedBefore = GC.GetTotalAllocatedBytes(precise: true);
        var startedAt = Stopwatch.GetTimestamp();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.OpenAsync(TestCheckout.At(repository.Path), "shared.txt", CancellationToken.None));

        var elapsed = Stopwatch.GetElapsedTime(startedAt);
        var allocated = GC.GetTotalAllocatedBytes(true) - allocatedBefore;
        output.WriteLine(
            $"ElapsedMs={elapsed.TotalMilliseconds:F2}; AllocatedBytes={allocated:N0}");
        Assert.True(elapsed < TimeSpan.FromMilliseconds(100), $"Preflight took {elapsed}.");
        Assert.True(allocated < 500_000, $"Preflight allocated {allocated:N0} bytes.");
    }

    private sealed class FailedTool : IConflictMergeToolRunner
    {
        public Task<ConflictMergeToolResult> RunAsync(
            ConflictToolSnapshot snapshot,
            string gitDirectory,
            string path,
            CancellationToken cancellationToken) =>
            Task.FromResult(new ConflictMergeToolResult(1, string.Empty, "expected failure"));
    }
}
