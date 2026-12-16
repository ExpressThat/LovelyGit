using ExpressThat.LovelyGit.Services.Git.CommitSearch;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using LovelyGit.Tests.Git.WorkingTree;

namespace LovelyGit.Tests.Git.CommitSearch;

public sealed class SearchSessionIdentityTests
{
    [Theory]
    [InlineData("HEAD")]
    [InlineData("objects")]
    public async Task MissingMetadataStopsSearchAndRetryWorksAfterRepair(string item)
    {
        using var root = TemporaryDirectory.Create("lovelygit-search-metadata-");
        var hash = InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(root.Path));
        var path = Path.Combine(root.Path, ".git", item);
        var backup = Path.Combine(root.Path, "offline");
        if (item == "HEAD") File.Move(path, backup);
        else Directory.Move(path, backup);
        using var service = new CommitSearchService();
        var id = Guid.NewGuid();
        Task<CommitSearchResponse> Search() =>
            service.SearchAsync(id, root.Path, hash, "", "", null, null, 10, true);

        var error = await Assert.ThrowsAnyAsync<IOException>(Search);
        Assert.Contains(item, error.Message);
        Assert.False(Path.Exists(path));
        Assert.Equal(0, service.RetainedSessionCount);
        if (item == "HEAD") File.Move(backup, path);
        else Directory.Move(backup, path);
        Assert.Equal(hash, Assert.Single((await Search()).Results).Hash);
    }

    [Fact]
    public async Task SessionRejectsAnEqualLengthHeadSwitchWithPreservedTimestamp()
    {
        using var root = TemporaryDirectory.Create("lovelygit-search-branch-");
        var hash = InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(root.Path));
        var git = Path.Combine(root.Path, ".git");
        var head = Path.Combine(git, "HEAD");
        File.WriteAllText(Path.Combine(git, "refs", "heads", "next"), hash + "\n");
        File.WriteAllText(head, "ref: refs/heads/main\n");
        var stamp = File.GetLastWriteTimeUtc(head);
        using var session = await NativeCommitSearchSession.OpenAsync(root.Path, "term", "", "",
            null, null, 10, default);
        var paths = await GitRepositoryDiscovery.ResolveRepositoryPathsAsync(root.Path, default);
        Task<bool> Matches(CancellationToken token) =>
            session.MatchesAsync(paths, "term", "", "", null, null, 10, token);
        Assert.True(await Matches(default));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Matches(new CancellationToken(true)));

        File.WriteAllText(head, "ref: refs/heads/next\n");
        File.SetLastWriteTimeUtc(head, stamp);
        Assert.False(await Matches(default));
        Assert.Equal("ref: refs/heads/next\n", File.ReadAllText(head));
    }

    [Fact]
    public async Task CancelledHashSearchDoesNotSurfaceASupersededDirectResult()
    {
        using var root = TemporaryDirectory.Create("lovelygit-search-direct-");
        var hash = InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(root.Path));
        using var session = await NativeCommitSearchSession.OpenAsync(root.Path, hash, "", "",
            null, null, 10, default);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            session.ScanAsync(10, Timeout.InfiniteTimeSpan, new CancellationToken(true)));
        var retry = await session.ScanAsync(10, Timeout.InfiniteTimeSpan, default);
        Assert.Equal(hash, Assert.Single(retry.Results).Hash);
        Assert.False(retry.IsPartial);
    }
}
