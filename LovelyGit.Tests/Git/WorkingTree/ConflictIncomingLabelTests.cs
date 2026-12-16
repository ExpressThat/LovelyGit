using ExpressThat.LovelyGit.Services.Git.CommitGraph.Models;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using ExpressThat.LovelyGit.Services.Git.WorkingTree.Models;
using LovelyGit.Tests.Git.RepositoryOperations;

namespace LovelyGit.Tests.Git.WorkingTree;

public sealed class ConflictIncomingLabelTests
{
    [Theory]
    [InlineData("packed")]
    [InlineData("loose")]
    [InlineData("parallel")]
    [InlineData("lock")]
    public async Task OptionalBranchMetadataNeverHidesTheIncomingVersion(string unavailable)
    {
        using var repository = TestRepository.CreateConflicted();
        var git = Path.Combine(repository.Path, ".git");
        var current = await repository.GetHeadHashAsync();
        var incoming = File.ReadAllText(Path.Combine(git, "MERGE_HEAD")).Trim();
        var file = Path.Combine(repository.Path, "shared.txt");
        var contents = File.ReadAllBytes(file);
        var index = File.ReadAllBytes(Path.Combine(git, "index"));
        var service = new ConflictResolutionService(new WorkingTreeIndexService(repository.Git));
        Task<ConflictResolutionResponse> Read() => service.ReadAsync(
            repository.Path, "shared.txt", CommitDiffViewMode.SideBySide, false, default);

        await repository.RunGitAsync("pack-refs", "--all", "--prune");
        Assert.False(File.Exists(Path.Combine(git, "refs", "heads", "conflict")));
        RemoteRepositoryTemplate.WriteRef(git, "refs/remotes/origin/topic", incoming);
        if (unavailable == "parallel")
        {
            for (var i = 0; i < 20; i++)
                RemoteRepositoryTemplate.WriteRef(git, $"refs/heads/z-{i}", incoming);
        }
        var denied = Path.Combine(git, "packed-refs");
        if (unavailable != "packed")
        {
            var name = unavailable == "lock" ? "a.lock" : "z-topic";
            RemoteRepositoryTemplate.WriteRef(git, $"refs/heads/{name}", incoming);
            denied = Path.Combine(git, "refs", "heads", name);
        }

        using (File.Open(denied, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var fallback = await Read();
            Assert.Equal("main", fallback.CurrentSource.RefName);
            if (unavailable == "packed") Assert.NotEqual(current, fallback.CurrentSource.ObjectId);
            else Assert.Equal(current, fallback.CurrentSource.ObjectId);
            Assert.Equal(incoming, fallback.IncomingSource.ObjectId);
            Assert.Equal(unavailable == "lock" ? "conflict" : null, fallback.IncomingSource.RefName);
            Assert.Equal("feature", fallback.Theirs.Text);
            Assert.Single(fallback.Hunks);
        }

        var recovered = await Read();
        Assert.Equal("conflict", recovered.IncomingSource.RefName);
        Assert.Equal(incoming, recovered.IncomingSource.ObjectId);
        Assert.Equal("main", recovered.CurrentSource.RefName);
        Assert.Equal(current, recovered.CurrentSource.ObjectId);
        Assert.Equal(contents, File.ReadAllBytes(file));
        Assert.Equal(index, File.ReadAllBytes(Path.Combine(git, "index")));
        Assert.Equal(incoming, File.ReadAllText(Path.Combine(git, "MERGE_HEAD")).Trim());
    }
}
