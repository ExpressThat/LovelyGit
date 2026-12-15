using ExpressThat.LovelyGit.Services.Git.CommitSearch;
using LovelyGit.Tests.Git.WorkingTree;

namespace LovelyGit.Tests.Git.CommitSearch;

public sealed class DeepCommitSearchTests
{
    [Fact]
    public async Task ExpandedResultsUseTheSameHashTieBreakAcrossBothPartsOfHistory()
    {
        using var root = TemporaryDirectory.Create("lovelygit-search-equal-dates-");
        var head = InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(root.Path));
        var commits = Enumerable.Range(1, 120)
            .Select(i => new GitTestCommit("2024-01-01T00:00:00Z", $"same timestamp {i}"))
            .ToArray();
        var hashes = await GitFastImportFixtureSeeder.SeedLinearCommitsAsync(
            root.Path, "refs/heads/main", head, commits);
        using var service = new CommitSearchService();
        var id = Guid.NewGuid();
        Task<CommitSearchResponse> Search(int limit, bool deep) =>
            service.SearchAsync(id, root.Path, "same timestamp", "", "", null, null, limit, deep);

        var quick = await Search(50, false);
        Assert.True(quick.IsPartial);
        Assert.Equal(64, quick.MatchingCommitCount);
        Assert.Equal(hashes.TakeLast(64).Order(StringComparer.Ordinal).Take(50),
            quick.Results.Select(row => row.Hash));

        var expanded = await Search(100, true);
        Assert.Equal(120, expanded.MatchingCommitCount);
        Assert.Equal(121, expanded.ScannedCommitCount);
        Assert.Equal(hashes.Order(StringComparer.Ordinal).Take(100), expanded.Results.Select(row => row.Hash));
        Assert.False(expanded.IsPartial);
        Assert.Equal(0, service.RetainedSessionCount);
    }

    [Fact]
    public async Task AFailedObjectReadCanRetryTheSameCommitAfterRecovery()
    {
        using var root = TemporaryDirectory.Create("lovelygit-search-recovered-object-");
        var hash = InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(root.Path));
        // Opening the session caches its starting commit. Interrupt the next
        // read at its parent, which has not yet been materialized.
        await GitFastImportFixtureSeeder.SeedLinearCommitsAsync(
            root.Path, "refs/heads/main", hash,
            [new GitTestCommit("2025-01-01T00:00:00Z", "New tip")]);
        using var session = await NativeCommitSearchSession.OpenAsync(
            root.Path, "initial", "", "", null, null, 10, default);
        var first = await session.ScanAsync(1, Timeout.InfiniteTimeSpan, default);
        Assert.True(first.IsPartial);
        Assert.Empty(first.Results);
        var source = Path.Combine(root.Path, ".git", "objects", hash[..2], hash[2..]);
        var missing = Path.Combine(root.Path, "offline");
        File.Move(source, missing);
        var error = await Assert.ThrowsAsync<FileNotFoundException>(() =>
            session.ScanAsync(10, Timeout.InfiniteTimeSpan, default));
        Assert.Contains(hash, error.Message);
        Assert.False(File.Exists(source));

        File.Move(missing, source);
        var retry = await session.ScanAsync(10, Timeout.InfiniteTimeSpan, default);
        Assert.Equal(hash, Assert.Single(retry.Results).Hash);
        Assert.Equal(1, retry.MatchingCommitCount);
        Assert.Equal(2, retry.ScannedCommitCount);
        Assert.False(retry.IsPartial);
    }

    [Fact]
    public async Task NarrowingResultsPreservesTheTotalAndChangedFiltersStartFresh()
    {
        var directory = CommitSearchServiceSessionTests.CopyHistory("lovelygit-search-narrow-");
        try
        {
            using var service = new CommitSearchService();
            var id = Guid.NewGuid();
            Task<CommitSearchResponse> Search(int limit, bool deep, string scope = "") =>
                service.SearchAsync(id, directory.FullName, "", "LovelyGit Test", scope, null, null, limit, deep);
            Assert.True((await Search(50, false)).IsPartial);
            var narrowed = await Search(2, true);
            Assert.Equal(66, narrowed.MatchingCommitCount);
            Assert.Equal(["newest session needle", "commit 64"], narrowed.Results.Select(row => row.Subject));

            Assert.True((await Search(50, false)).IsPartial);
            var failure = await Assert.ThrowsAsync<ArgumentException>(() => Search(100, true, "missing-branch"));
            Assert.Contains("Git ref not found", failure.Message);
            Assert.Equal(0, service.RetainedSessionCount);
            var retry = await Search(100, true, "master");
            Assert.Equal(66, retry.Results.Count);
        }
        finally
        {
            RepositoryTemplateLifetime.DeleteDirectory(directory);
        }
    }
}
