using ExpressThat.LovelyGit.Services.Git.CommitSearch;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using LovelyGit.Tests.Git.Branches;

namespace LovelyGit.Tests.Git.CommitSearch;

public sealed class NativeCommitSearchSessionTests
{
    [Fact]
    public async Task ScanAsync_ContinuesFromPreviousFrontier()
    {
        using var repository = TemporaryGitRepository.Create();
        await CommitAsync(repository, "first commit", "continuation needle", "newest commit");
        using var session = await OpenAsync(repository, "continuation needle");

        var initial = await session.ScanAsync(
            2, Timeout.InfiniteTimeSpan, CancellationToken.None);
        var completed = await session.ScanAsync(
            100, Timeout.InfiniteTimeSpan, CancellationToken.None);

        Assert.Equal(2, initial.ScannedCommitCount);
        Assert.True(initial.IsPartial);
        Assert.Equal(4, completed.ScannedCommitCount);
        Assert.Equal("continuation needle", Assert.Single(completed.Results).Subject);
        Assert.False(completed.IsPartial);
    }

    [Fact]
    public async Task ScanAsync_CancellationPreservesFrontierForRetry()
    {
        using var repository = TemporaryGitRepository.Create();
        await CommitAsync(repository, "retry needle");
        using var session = await OpenAsync(repository, "retry needle");
        var initial = await session.ScanAsync(
            1, Timeout.InfiniteTimeSpan, CancellationToken.None);
        using var source = new CancellationTokenSource();
        source.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(() => session.ScanAsync(
            100, Timeout.InfiniteTimeSpan, source.Token));
        var retry = await session.ScanAsync(
            100, Timeout.InfiniteTimeSpan, CancellationToken.None);

        Assert.Equal(1, initial.ScannedCommitCount);
        Assert.Equal(2, retry.ScannedCommitCount);
        Assert.Single(retry.Results);
        Assert.False(retry.IsPartial);
    }

    [Fact]
    public async Task ScanAsync_StartsItsBudgetAfterRepositoryOpeningAndCallerDelay()
    {
        using var repository = TemporaryGitRepository.Create();
        await CommitAsync(repository, "first", "second", "third");
        using var session = await OpenAsync(repository, "missing search text");
        await Task.Delay(75);

        var response = await session.ScanAsync(
            100, TimeSpan.FromMilliseconds(50), CancellationToken.None);

        Assert.Equal(4, response.ScannedCommitCount);
        Assert.False(response.IsPartial);
    }

    [Fact]
    public async Task Matches_RejectsChangedRepositoryRefs()
    {
        using var repository = TemporaryGitRepository.Create();
        using var session = await OpenAsync(repository, "initial");
        await CommitAsync(repository, "repository changed");

        var paths = await GitRepositoryDiscovery.ResolveRepositoryPathsAsync(repository.Path, default);
        Assert.False(await session.MatchesAsync(
            paths, "initial", string.Empty, string.Empty, null, null, 10, default));
    }

    private static Task<NativeCommitSearchSession> OpenAsync(
        TemporaryGitRepository repository,
        string query) =>
        NativeCommitSearchSession.OpenAsync(
            repository.Path,
            query,
            string.Empty,
            string.Empty,
            null,
            null,
            10,
            CancellationToken.None);

    private static Task<IReadOnlyList<string>> CommitAsync(
        TemporaryGitRepository repository,
        params string[] subjects) =>
        GitFastImportFixtureSeeder.SeedLinearCommitsAsync(
            repository.Path,
            "refs/heads/master",
            repository.HeadCommitHash,
            subjects.Select((subject, index) => new GitTestCommit(
                $"2024-01-{index + 1:00}T00:00:00Z",
                subject)).ToArray());
}
