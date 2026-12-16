using ExpressThat.LovelyGit.Services.Data;
using ExpressThat.LovelyGit.Services.Data.Repositorys;
using ExpressThat.LovelyGit.Services.Git.CommitGraph;
using ExpressThat.LovelyGit.Services.Git.CommitGraph.Models;
using LovelyGit.Tests.Git.WorkingTree;

namespace LovelyGit.Tests.Git.CommitGraph;

public sealed class CommitFileDiffIdentityTests
{
    [Fact]
    public async Task PendingRenameCannotServeAnotherSourceWithTheSameDestination()
    {
        using var fixture = RepositoryFixture.Create();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var resume = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cache = new FakeCache
        {
            Save = async (_, _) =>
            {
                entered.TrySetResult();
                await resume.Task;
            },
        };
        using var service = new CommitFileDiffService(cache, true);
        try
        {
            var renamed = await Read(service, fixture, RepositoryFixture.Previous);
            AssertSource(renamed, "legacy");
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Same(renamed, await Read(service, fixture, RepositoryFixture.Previous));
            var plain = await Read(service, fixture, "");
            AssertSource(plain, "before");
            Assert.Same(plain, await Read(service, fixture, null));
        }
        finally
        {
            resume.TrySetResult();
        }
    }

    [Fact]
    public async Task ReopenedCacheKeepsEachPathPairAndTheOrdinaryDiffSeparate()
    {
        using var fixture = RepositoryFixture.Create();
        using var cacheRoot = TemporaryDirectory.Create("lovelygit-diff-pairs-");
        var database = Path.Combine(cacheRoot.Path, "cache.blite");
        GitRepoCacheDbContext.RegisterBsonKeys(database);
        using (var db = new GitRepoCacheDbContext(database))
        {
            var cache = new CommitGraphRepository(db);
            using var service = new CommitFileDiffService(cache);
            AssertSource(await Read(service, fixture, RepositoryFixture.Previous), "legacy");
            await WaitForEntries(cache, 1);
            AssertSource(await Read(service, fixture, null), "before");
            await WaitForEntries(cache, 2);
        }

        using var reopened = new GitRepoCacheDbContext(database);
        using var reader = new CommitFileDiffService(new CommitGraphRepository(reopened));
        // No object database is available to mask a failed persistent lookup.
        Directory.Move(Path.Combine(fixture.Path, ".git"), Path.Combine(fixture.Path, "away"));
        AssertSource(await Read(reader, fixture, null), "before");
        AssertSource(await Read(reader, fixture, RepositoryFixture.Previous), "legacy");
    }

    [Theory]
    [InlineData("hash")]
    [InlineData("path")]
    [InlineData("mode")]
    [InlineData("broken")]
    [InlineData("offline")]
    [InlineData("cold")]
    public async Task InvalidOrUnavailableCacheRebuildsInOneLookup(string problem)
    {
        using var fixture = RepositoryFixture.Create();
        var reads = 0;
        var cache = new FakeCache
        {
            Get = () =>
            {
                reads++;
                if (problem == "offline") throw new IOException("Storage unavailable");
                if (problem == "cold") return null;
                return new CommitFileDiffResponse
                {
                    CommitHash = problem == "hash" ? new string('e', 40) : fixture.CommitId.Value,
                    Path = problem == "path" ? "Sample.txt" : "sample.txt",
                    ViewMode = problem == "mode" ? CommitDiffViewMode.Combined : CommitDiffViewMode.SideBySide,
                    HasDifferences = problem == "broken",
                    Status = "Other",
                };
            },
        };
        using var service = new CommitFileDiffService(cache, true);
        var result = await Read(service, fixture, null);
        AssertSource(result, "before");
        Assert.Equal(fixture.CommitId.Value, result.CommitHash);
        Assert.Equal(1, reads);
        Assert.Equal(0, cache.Clears);
        if (problem is "cold" or "offline") Assert.Empty(cache.Removed);
        else Assert.Equal("sample.txt", Assert.Single(cache.Removed).Path);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CancelledCacheHitDoesNotReturnDataOrScheduleASave(bool before)
    {
        using var fixture = RepositoryFixture.Create();
        using var stop = new CancellationTokenSource();
        var lookups = 0;
        var saves = 0;
        var cache = new FakeCache
        {
            Get = () =>
            {
                lookups++;
                stop.Cancel();
                return new CommitFileDiffResponse { CommitHash = fixture.CommitId.Value, Path = "sample.txt" };
            },
            Save = (_, _) =>
            {
                saves++;
                return Task.CompletedTask;
            },
        };
        using var service = new CommitFileDiffService(cache, true);
        if (before) stop.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Read(service, fixture, null, stop.Token));
        Assert.Equal(before ? 0 : 1, lookups);
        Assert.Equal(0, saves);
        cache.Get = () => null;
        AssertSource(await Read(service, fixture, null), "before");
    }

    private static async Task WaitForEntries(CommitGraphRepository cache, int count)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (true)
        {
            var seen = 0;
            await foreach (var entry in cache.GetCommitFileDiffEntriesAsync(Guid.Empty))
            {
                Assert.Equal("sample.txt", entry.Path);
                seen++;
            }
            if (seen == count) return;
            await Task.Delay(10, timeout.Token);
        }
    }

    private static Task<CommitFileDiffResponse> Read(CommitFileDiffService service, RepositoryFixture fixture,
        string? oldPath, CancellationToken token = default) =>
        service.GetCommitFileDiffAsync(Guid.Empty, fixture.Path, fixture.CommitId.Value, 0, "sample.txt",
            oldPath, CommitDiffViewMode.SideBySide, false, token);

    private static void AssertSource(CommitFileDiffResponse result, string text)
    {
        Assert.Equal(text == "legacy" ? "Renamed" : "Modified", result.Status);
        Assert.Equal("sample.txt", result.Path);
        Assert.Equal(CommitDiffViewMode.SideBySide, result.ViewMode);
        Assert.Contains(result.Lines, line => line.OldText == text);
        Assert.Contains(result.Lines, line => line.NewText == "after");
    }
}
