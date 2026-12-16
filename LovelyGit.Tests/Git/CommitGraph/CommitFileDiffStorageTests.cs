using ExpressThat.LovelyGit.Services.Data;
using ExpressThat.LovelyGit.Services.Data.Repositorys;
using ExpressThat.LovelyGit.Services.Git.CommitGraph;
using ExpressThat.LovelyGit.Services.Git.CommitGraph.Models;
using LovelyGit.Tests.Git.WorkingTree;

namespace LovelyGit.Tests.Git.CommitGraph;

public sealed class CommitFileDiffStorageTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MissingOrMismatchedLineCannotShowAPartialDiff(bool replace)
    {
        using var directory = TemporaryDirectory.Create("lovelygit-diff-records-");
        var database = Path.Combine(directory.Path, "cache.blite");
        GitRepoCacheDbContext.RegisterBsonKeys(database);
        using var db = new GitRepoCacheDbContext(database);
        var cache = new CommitFileDiffCacheRepository(db);
        var key = new CommitDiffKey(Guid.NewGuid(), new string('c', 40), "one.txt", CommitDiffViewMode.Combined, true);
        var response = new CommitFileDiffResponse
        {
            CommitHash = key.CommitHash,
            ViewMode = key.ViewMode,
            Path = key.Path,
            HasDifferences = true,
            Status = "Added",
            Lines = [new() { Text = "first" }, new() { Text = "second" }],
        };
        await cache.SaveAsync(key, response, default);
        var first = await cache.GetCommitFileDiffLineEntriesAsync(key.RepositoryId).FirstAsync();
        var sibling = key with { OldPath = "old.txt" };
        await cache.SaveAsync(sibling, response with { Status = "Renamed" }, default);

        using (var transaction = db.BeginTransaction())
        {
            using var retention = BLiteTransactionRetention.Track(transaction);
            if (replace)
                await db.CommitFileDiffLines.UpdateAsync(first with { Path = "other.txt" }, transaction);
            else
                await db.CommitFileDiffLines.DeleteAsync(first.Id, transaction);
            await db.SaveChangesAsync(transaction);
        }

        Assert.Null(await cache.GetAsync(key, default));
        var intact = await cache.GetAsync(sibling, default);
        Assert.Equal("Renamed", intact!.Status);
        Assert.Equal(["first", "second"], intact.Lines.Select(line => line.Text));
        await cache.SaveAsync(key, response, default);
        Assert.Equal(2, (await cache.GetAsync(key, default))!.Lines.Count);
        await cache.RemoveAsync(key, default);
        Assert.False(await cache.HasAsync(key, default));
        Assert.True(await cache.HasAsync(sibling, default));
    }

    [Fact]
    public async Task PreparationSavesBothRenameViewsAndRepairsOnlyTheMissingView()
    {
        using var fixture = RepositoryFixture.Create();
        using var directory = TemporaryDirectory.Create("lovelygit-prepared-rename-");
        var database = Path.Combine(directory.Path, "cache.blite");
        GitRepoCacheDbContext.RegisterBsonKeys(database);
        using var db = new GitRepoCacheDbContext(database);
        var repository = new CommitGraphRepository(db);
        var cache = repository.FileDiffCache;
        var id = Guid.NewGuid();
        var hash = fixture.CommitId.Value;
        var file = new CommitChangedFile { Path = "sample.txt", OldPath = RepositoryFixture.Previous, Status = "Renamed" };
        var side = new CommitDiffKey(id, hash, file.Path, CommitDiffViewMode.SideBySide, false, file.OldPath);
        var combined = side with { ViewMode = CommitDiffViewMode.Combined };
        using var service = new CommitFileDiffService(repository);
        Task Prepare() => service.StartPreparingCommitDiffs(id, new CommitDetailsSource(fixture.Path), hash, [file])
            .WaitAsync(TimeSpan.FromSeconds(5));

        await Prepare();
        Assert.False(await cache.HasAsync(side with { OldPath = null }, default));
        Assert.False(await cache.HasAsync(side with { IgnoreWhitespace = true }, default));
        Assert.Contains((await cache.GetAsync(side, default))!.Lines, line => line.OldText == "legacy");
        Assert.Contains((await cache.GetAsync(combined, default))!.Lines, line => line.Text == "legacy");
        await cache.RemoveAsync(side, default);
        Assert.False(await cache.HasAsync(side, default));
        Assert.True(await cache.HasAsync(combined, default));
        await Prepare();
        Assert.Contains((await cache.GetAsync(side, default))!.Lines, line => line.OldText == "legacy");
        Assert.Equal("Renamed", (await cache.GetAsync(combined, default))!.Status);
    }
}
