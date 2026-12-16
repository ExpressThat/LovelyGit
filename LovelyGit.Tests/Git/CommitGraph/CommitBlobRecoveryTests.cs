using ExpressThat.LovelyGit.Services.Git.CommitGraph;
using ExpressThat.LovelyGit.Services.Git.CommitGraph.Details;
using ExpressThat.LovelyGit.Services.Git.CommitGraph.Models;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

namespace LovelyGit.Tests.Git.CommitGraph;

public sealed class CommitBlobRecoveryTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task MissingObjectDoesNotPoisonDetailsPatchOrEitherDiffLayout(bool parent)
    {
        using var fixture = RepositoryFixture.Create();
        var missing = await BlobPath(fixture, parent);
        var saves = 0;
        var details = new CommitDetailsService(
            (_, _, _) => Task.FromResult<CommitDetailsResponse?>(null),
            (_, _, _, _) =>
            {
                saves++;
                return Task.CompletedTask;
            }, true);
        var diffSaves = 0;
        var cache = new FakeCache
        {
            Save = (_, _) =>
            {
                Interlocked.Increment(ref diffSaves);
                return Task.CompletedTask;
            },
        };
        using var diffs = new CommitFileDiffService(cache, true);
        var patches = new CommitPatchService();

        Task<CommitDetailsResponse> Details() =>
            details.GetCommitDetailsAsync(Guid.Empty, fixture.Path, fixture.CommitId, default);
        Task<CommitFileDiffResponse> Diff(CommitDiffViewMode view) =>
            diffs.GetCommitFileDiffAsync(Guid.Empty, fixture.Path, fixture.CommitId.Value, 0,
                "sample.txt", null, view, false, default);
        Task<CommitPatchResponse> Patch() =>
            patches.GetCommitPatchAsync(fixture.Path, fixture.CommitId, default);

        File.Move(missing, missing + ".offline");
        try
        {
            var error = await Assert.ThrowsAsync<BlobReadException>(() => Diff(CommitDiffViewMode.SideBySide));
            Assert.Contains("Git object", error.Message);
            Assert.IsType<FileNotFoundException>(error.InnerException);
            await Assert.ThrowsAsync<BlobReadException>(() => Diff(CommitDiffViewMode.Combined));
            await Assert.ThrowsAsync<BlobReadException>(Patch);

            var partial = await Details();
            Assert.False(partial.HasLineStats);
            Assert.True(partial.HasUnavailableObjects);
            Assert.Contains(partial.ChangedFiles, file => file.Path == "sample.txt" && !file.IsBinary);
            Assert.Contains(partial.ChangedFiles, file => file.Path == RepositoryFixture.Previous);
            Assert.Equal(0, saves);
            Assert.Equal(0, Volatile.Read(ref diffSaves));
            Assert.Empty(cache.Removed);
            Assert.False(File.Exists(missing));
        }
        finally
        {
            File.Move(missing + ".offline", missing);
        }

        var recovered = await Details();
        Assert.True(recovered.HasLineStats);
        Assert.False(recovered.HasUnavailableObjects);
        Assert.Equal(1, saves);
        Assert.True(recovered.Stats.Additions > 0);
        Assert.Contains("+added", (await Patch()).Patch);
        var side = await Diff(CommitDiffViewMode.SideBySide);
        Assert.False(side.IsBinary);
        Assert.Contains(side.Lines, line => line.OldText == "before");
        var combined = await Diff(CommitDiffViewMode.Combined);
        Assert.Contains(combined.Lines, line => line.Text == "added");
        Assert.Equal("after\nadded\n", File.ReadAllText(Path.Combine(fixture.Path, "sample.txt")));
    }

    [Fact]
    public async Task InvalidBlobTypeIsNotBinaryAndDoesNotSwallowCancellation()
    {
        using var fixture = RepositoryFixture.Create();
        using var repo = await LovelyGitRepository.OpenObjectDatabaseAsync(fixture.Path, default);
        var analyzer = new BlobLineAnalyzer(repo);
        var wrongType = new GitTreeFile("sample.txt", fixture.CommitId, "100644");
        var error = await Assert.ThrowsAsync<BlobReadException>(
            () => analyzer.ReadTextAsync(wrongType, default).AsTask());
        Assert.IsType<InvalidDataException>(error.InnerException);
        await Assert.ThrowsAsync<BlobReadException>(() => analyzer.SummarizeAsync(wrongType, default).AsTask());
        await Assert.ThrowsAsync<BlobReadException>(() => analyzer.AnalyzeAsync(wrongType, default).AsTask());
        var cancelled = new CancellationToken(true);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => analyzer.AnalyzeAsync(wrongType, cancelled).AsTask());
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => analyzer.SummarizeAsync(wrongType, cancelled).AsTask());
    }

    [Fact]
    public async Task GitlinksAreNotBlobsAndCancellationStillWins()
    {
        using var fixture = RepositoryFixture.Create();
        using var repo = await LovelyGitRepository.OpenObjectDatabaseAsync(fixture.Path, default);
        var analyzer = new BlobLineAnalyzer(repo);
        var link = new GitTreeFile("dependency", fixture.CommitId, "160000");
        Assert.True((await analyzer.ReadTextAsync(link, default)).IsBinary);
        Assert.True((await analyzer.AnalyzeAsync(link, default)).IsBinary);
        Assert.True((await analyzer.SummarizeAsync(link, default)).IsBinary);
        var cancelled = new CancellationToken(true);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => analyzer.ReadTextAsync(link, cancelled).AsTask());
    }

    private static async Task<string> BlobPath(RepositoryFixture fixture, bool parent)
    {
        using var repo = await LovelyGitRepository.OpenObjectDatabaseAsync(fixture.Path, default);
        var commit = await repo.GetCommitAsync(fixture.CommitId, default);
        if (parent) commit = await repo.GetCommitAsync(commit.GetParentHash(0), default);
        var tree = commit.TreeHash ?? throw new InvalidDataException();
        var file = await repo.TryGetTreeFileAsync(tree, "sample.txt", default);
        Assert.NotNull(file);
        var id = file.ObjectId.Value;
        return Path.Combine(fixture.Path, ".git", "objects", id[..2], id[2..]);
    }
}
