using ExpressThat.LovelyGit.Services.Git.CommitSearch;
using LovelyGit.Tests.Git.Branches;
using LovelyGit.Tests.Git.WorkingTree;

namespace LovelyGit.Tests.Git.CommitSearch;

public sealed class UnavailableHistoryTests
{
    [Fact]
    public async Task MissingPackIndexIsRetryableAndNeverReportedAsAnEmptySearch()
    {
        var directory = CommitSearchServiceSessionTests.CopyHistory("lovelygit-search-pack-");
        try
        {
            using var service = new CommitSearchService();
            var id = Guid.NewGuid();
            var root = directory.FullName;
            var pack = Path.Combine(root, ".git", "objects", "pack");
            var index = Assert.Single(Directory.EnumerateFiles(pack, "*.idx"));
            var away = index + ".away";
            Task<CommitSearchResponse> Search() =>
                service.SearchAsync(id, root, "needle", "", "", null, null, 10, false);

            File.Move(index, away);
            var failure = await Assert.ThrowsAsync<IOException>(Search);
            Assert.Contains("could not read", failure.Message);
            Assert.False(File.Exists(index));
            Assert.Equal(0, service.RetainedSessionCount);

            File.Move(away, index);
            var restored = await Search();
            Assert.Equal("newest session needle", Assert.Single(restored.Results).Subject);
            Assert.Equal(0, restored.UnreadableTipCount);
        }
        finally
        {
            TemporaryGitDirectory.Delete(directory);
        }
    }

    [Fact]
    public async Task BrokenBranchesPreserveHealthyMatchesAndAreRetriedAfterRepair()
    {
        var directory = CommitSearchServiceSessionTests.CopyHistory("lovelygit-search-mixed-");
        try
        {
            using var service = new CommitSearchService();
            var id = Guid.NewGuid();
            var root = directory.FullName;
            var heads = Path.Combine(root, ".git", "refs", "heads");
            var missing = Path.Combine(heads, "missing");
            var duplicate = Path.Combine(heads, "duplicate");
            var broken = new string('b', 40);
            File.WriteAllText(missing, broken);
            File.WriteAllText(duplicate, broken);
            Task<CommitSearchResponse> Search(bool deep) =>
                service.SearchAsync(id, root, "needle", "", "", null, null, 10, deep);

            var partial = await Search(false);
            Assert.True(partial.IsPartial);
            Assert.Equal(1, partial.UnreadableTipCount);
            Assert.Equal("newest session needle", Assert.Single(partial.Results).Subject);
            Assert.Equal(0, service.RetainedSessionCount);
            Assert.Equal(broken, File.ReadAllText(missing));

            var tip = File.ReadAllText(Path.Combine(heads, "master"));
            File.WriteAllText(missing, tip);
            File.WriteAllText(duplicate, tip);
            var repaired = await Search(true);
            Assert.Equal(0, repaired.UnreadableTipCount);
            Assert.False(repaired.IsPartial);
            Assert.Equal(66, repaired.ScannedCommitCount);
            Assert.Equal(Assert.Single(partial.Results).Hash, Assert.Single(repaired.Results).Hash);
        }
        finally
        {
            TemporaryGitDirectory.Delete(directory);
        }
    }

    [Fact]
    public async Task UnbornBranchHasNoHistoryAndTagsCanPointAtTrees()
    {
        using var root = TemporaryDirectory.Create("lovelygit-search-empty-");
        var git = Path.Combine(root.Path, ".git");
        using var service = new CommitSearchService();
        var id = Guid.NewGuid();
        Task<CommitSearchResponse> Search() =>
            service.SearchAsync(id, root.Path, "initial", "", "", null, null, 10, false);
        InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(root.Path));
        var head = Path.Combine(git, "refs", "heads", "main");
        var tip = File.ReadAllText(head);
        File.Move(head, Path.Combine(root.Path, "saved-tip"));
        var empty = await Search();
        Assert.Empty(empty.Results);
        Assert.Equal(0, empty.UnreadableTipCount);

        File.WriteAllText(head, tip);
        var treeTag = Path.Combine(git, "refs", "tags", "empty-tree");
        File.WriteAllText(treeTag, "4b825dc642cb6eb9a060e54bf8d69288fbee4904\n");
        var normal = await Search();
        Assert.Equal(0, normal.UnreadableTipCount);
        Assert.Equal(tip.Trim(), Assert.Single(normal.Results).Hash);
    }
}
