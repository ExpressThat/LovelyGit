using ExpressThat.LovelyGit.Services.Git.CommitSearch;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using LovelyGit.Tests.Git.Branches;

namespace LovelyGit.Tests.Git.CommitSearch;

public sealed partial class CommitSearchServiceSessionTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ABranchMovedBackBetweenPagesDoesNotKeepItsFormerTopMatch(bool packed)
    {
        var (directory, _) = Template.CreateCopy("lovelygit-deep-rewind-");
        try
        {
            using var service = new CommitSearchService();
            var id = Guid.NewGuid();
            using var repository = await LovelyGitRepository.OpenAsync(directory.FullName, default);
            var tip = await repository.GetGraphCommitAsync(repository.HeadTarget!.Value, default);
            var previous = Assert.Single(tip.ParentHashes).Value;
            var file = Path.Combine(repository.GitDirectory, packed ? "packed-refs" : "refs/heads/selected");
            var existing = File.Exists(file) ? File.ReadAllText(file) : "";
            void Write(string value)
            {
                var content = packed ? existing + $"{value} refs/heads/selected\n" : value + "\n";
                File.WriteAllText(file, content);
            }
            Write(tip.Hash.Value);
            var stamp = File.GetLastWriteTimeUtc(file);

            Task<CommitSearchResponse> Search(bool deep) =>
                service.SearchAsync(id, directory.FullName, "newest session needle", "", "selected",
                    null, null, 10, deep);
            var initial = await Search(false);
            Assert.True(initial.IsPartial);
            Assert.Equal(tip.Hash.Value, Assert.Single(initial.Results).Hash);
            Write(previous);
            File.SetLastWriteTimeUtc(file, stamp);
            var current = await Search(true);

            Assert.Empty(current.Results);
            Assert.Equal(CommitCount - 1, current.ScannedCommitCount);
            Assert.Equal(0, current.MatchingCommitCount);
            Assert.False(current.IsPartial);
            Assert.Equal(0, service.RetainedSessionCount);
            Assert.Contains(previous, File.ReadAllText(file));
        }
        finally
        {
            TemporaryGitDirectory.Delete(directory);
        }
    }

    [Fact]
    public async Task FailureDuringRevalidationReleasesTheSessionAndCanBeRetried()
    {
        var (directory, _) = Template.CreateCopy("lovelygit-search-retry-");
        try
        {
            using var service = new CommitSearchService();
            var id = Guid.NewGuid();
            var initial = await SearchAsync(service, id, directory.FullName, deep: false);
            var tip = Assert.Single(initial.Results).Hash;
            Assert.True(initial.IsPartial);
            var head = Path.Combine(directory.FullName, ".git", "HEAD");
            using (File.Open(head, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                var error = await Assert.ThrowsAnyAsync<IOException>(() =>
                    SearchAsync(service, id, directory.FullName, deep: true));
                Assert.Contains("HEAD", error.Message);
            }

            Assert.Equal(0, service.RetainedSessionCount);
            Assert.False(service.ExpirationScheduled);
            var retry = await SearchAsync(service, id, directory.FullName, deep: true);
            Assert.Equal(tip, Assert.Single(retry.Results).Hash);
            Assert.Equal(CommitCount, retry.ScannedCommitCount);
        }
        finally
        {
            TemporaryGitDirectory.Delete(directory);
        }
    }
}
