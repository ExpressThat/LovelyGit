using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using LovelyGit.Tests.Git.RepositoryOperations;

namespace LovelyGit.Tests.Git.WorkingTree;

public sealed class IndexDirectoryTests
{
    private const string Child = "folder/private.txt";
    private const string Neighbor = "shared.txt";

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, true)]
    public async Task StalePathCannotStageOrUnstageDescendants(bool reverse, bool hidden)
    {
        using var repo = TestRepository.Create();
        var folder = Directory.CreateDirectory(Path.Combine(repo.Path, "folder"));
        var child = Path.Combine(repo.Path, Child);
        File.WriteAllText(child, "private");
        if (reverse || hidden) await repo.RunGitAsync("add", "--", Child);
        if (hidden)
        {
            File.Delete(child);
            folder.Delete();
        }

        await ExpectFolderRejectedAsync(repo, reverse);
        if (!hidden) Assert.Equal("private", File.ReadAllText(child));
        else Assert.False(Directory.Exists(folder.FullName));
    }

    [Fact]
    public async Task HiddenDescendantsInTheSharedIndexAreStillProtected()
    {
        using var repo = TestRepository.Create();
        Directory.CreateDirectory(Path.Combine(repo.Path, "folder"));
        File.WriteAllText(Path.Combine(repo.Path, Child), "hidden");
        await repo.RunGitAsync("add", Child);
        await repo.RunGitAsync("update-index", "--split-index");
        File.Delete(Path.Combine(repo.Path, Child));
        Directory.Delete(Path.Combine(repo.Path, "folder"));
        await ExpectFolderRejectedAsync(repo, false);
    }

    [Fact]
    public async Task NestedHeadTreeIsProtectedWhenTheIndexAndWorktreeAreEmptyBelowIt()
    {
        using var repo = TestRepository.Create();
        var folder = Directory.CreateDirectory(Path.Combine(repo.Path, "parent", "δ"));
        const string child = "parent/δ/private";
        await repo.CommitFileAsync(child, "private", "nested");
        File.Delete(Path.Combine(repo.Path, child));
        folder.Delete();
        await repo.RunGitAsync("add", "-A");
        var index = Path.Combine(repo.Path, ".git", "index");
        var before = File.ReadAllBytes(index);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new WorkingTreeIndexService(repo.Git).UnstageAsync(repo.Path, ["parent/δ"], false, default));
        Assert.Contains("parent/δ", error.Message);
        Assert.Equal(before, File.ReadAllBytes(index));
        Assert.False(Directory.Exists(folder.FullName));
    }

    [Fact]
    public async Task ATrackedSubmoduleStillStagesAsOneGitlink()
    {
        using var repo = TestRepository.Create();
        using var nested = TestRepository.Create();
        var oldHead = await nested.GetHeadHashAsync();
        await nested.CommitFileAsync(Neighbor, "changed", "move nested head");
        var next = await nested.GetHeadHashAsync();
        var module = Path.Combine(repo.Path, "module");
        Directory.Move(nested.Path, module);
        try
        {
            await repo.RunGitAsync("update-index", "--add", "--cacheinfo", $"160000,{oldHead},module");
            var index = Path.Combine(repo.Path, ".git", "index");
            var before = File.ReadAllBytes(index);
            var service = new WorkingTreeIndexService(repo.Git);
            await service.StageAsync(repo.Path, ["module"], false, default);
            var entries = await new GitIndexReader().ReadAsync(Path.GetDirectoryName(index)!, GitObjectFormat.Sha1, default);
            var entry = Assert.Single(entries, item => item.Path == "module");
            Assert.Equal("160000", entry.Mode);
            Assert.Equal(next, entry.ObjectId.Value);
            Assert.NotEqual(before, File.ReadAllBytes(index));
            Assert.Equal("changed", File.ReadAllText(Path.Combine(module, Neighbor)));
            Assert.DoesNotContain(entries, item => item.Path.StartsWith("module/"));
        }
        finally
        {
            Directory.Move(module, nested.Path);
        }
    }

    [Fact]
    public async Task UnstageCannotRestoreATreeWhoseLastFileWasDeleted()
    {
        using var repo = TestRepository.Create();
        var folder = Directory.CreateDirectory(Path.Combine(repo.Path, "folder"));
        await repo.CommitFileAsync(Child, "private", "tree");
        File.Delete(Path.Combine(repo.Path, Child));
        folder.Delete();
        await repo.RunGitAsync("add", "-A");

        await ExpectFolderRejectedAsync(repo, true);
        Assert.False(Directory.Exists(folder.FullName));
    }

    private static async Task ExpectFolderRejectedAsync(TestRepository repo, bool reverse)
    {
        var neighbor = Path.Combine(repo.Path, Neighbor);
        File.WriteAllText(neighbor, "edit");
        if (reverse) await repo.RunGitAsync("add", "--", Neighbor);
        var index = Path.Combine(repo.Path, ".git", "index");
        var before = File.ReadAllBytes(index);
        var service = new WorkingTreeIndexService(repo.Git);
        string[] selection = [Neighbor, "folder"];

        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() => reverse
            ? service.UnstageAsync(repo.Path, selection, false, default)
            : service.StageAsync(repo.Path, selection, false, default));

        Assert.Contains("folder", failure.Message);
        Assert.Contains("Refresh", failure.Message);
        Assert.Equal(before, File.ReadAllBytes(index));
        Assert.Equal("edit", File.ReadAllText(neighbor));
    }

    [Fact]
    public async Task ExactDeletionStillWorksBesideASimilarlyNamedDirectory()
    {
        using var repo = TestRepository.Create();
        Directory.CreateDirectory(Path.Combine(repo.Path, Neighbor + "-extra"));
        var sibling = Neighbor + "-extra/other.txt";
        File.WriteAllText(Path.Combine(repo.Path, sibling), "keep");
        await repo.RunGitAsync("add", "--", sibling);
        File.Delete(Path.Combine(repo.Path, Neighbor));
        var service = new WorkingTreeIndexService(repo.Git);
        var git = Path.Combine(repo.Path, ".git");
        var reader = new GitIndexReader();
        var before = await reader.ReadAsync(git, GitObjectFormat.Sha1, default);
        await service.StageAsync(repo.Path, [Neighbor], false, default);
        Assert.Equal(sibling, Assert.Single(await reader.ReadAsync(git, GitObjectFormat.Sha1, default)).Path);
        await service.UnstageAsync(repo.Path, [Neighbor], false, default);
        var after = await reader.ReadAsync(git, GitObjectFormat.Sha1, default);
        Assert.Equal(before.Select(x => (x.Path, x.ObjectId)), after.Select(x => (x.Path, x.ObjectId)));
        Assert.False(File.Exists(Path.Combine(repo.Path, Neighbor)));
    }
}
