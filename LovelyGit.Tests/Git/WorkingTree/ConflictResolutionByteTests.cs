using ExpressThat.LovelyGit.Services.Git.CommitGraph.Models;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using LovelyGit.Tests.Git.RepositoryOperations;

namespace LovelyGit.Tests.Git.WorkingTree;

public sealed class ConflictResolutionByteTests
{
    [Fact]
    public async Task ReadAsync_DoesNotRetainConflictBlobsInSharedObjectCache()
    {
        var unique = Guid.NewGuid().ToString("N");
        using var repository = await CreateConflictAsync($"current-{unique}", $"incoming-{unique}");
        var currentId = await ReadStageIdAsync(repository, 2);
        var incomingId = await ReadStageIdAsync(repository, 3);

        Assert.False(GitObjectStore.IsSharedObjectCached(currentId));
        Assert.False(GitObjectStore.IsSharedObjectCached(incomingId));

        var response = await new ConflictResolutionService(new WorkingTreeIndexService(repository.Git))
            .ReadAsync(
                repository.Path,
                "shared.txt",
                CommitDiffViewMode.SideBySide,
                ignoreWhitespace: false,
                CancellationToken.None);

        Assert.Equal($"current-{unique}", response.Ours.Text);
        Assert.Equal($"incoming-{unique}", response.Theirs.Text);
        Assert.False(GitObjectStore.IsSharedObjectCached(currentId));
        Assert.False(GitObjectStore.IsSharedObjectCached(incomingId));
    }

    [Theory]
    [InlineData("current\r\nincoming")]
    [InlineData("current\nincoming\n")]
    public async Task ResolveAsync_WritesExactUtf8BytesIncludingLineEndings(string resultText)
    {
        using var repository = await CreateConflictAsync();
        var service = new ConflictResolutionService(new WorkingTreeIndexService(repository.Git));
        var opened = await service.ReadAsync(
            repository.Path,
            "shared.txt",
            CommitDiffViewMode.SideBySide,
            ignoreWhitespace: false,
            CancellationToken.None);

        await service.ResolveAsync(
            TestCheckout.At(repository.Path),
            "shared.txt",
            opened.WorktreeFingerprint,
            resultText,
            source: null,
            deleteResult: false,
            CancellationToken.None);

        Assert.Equal(
            System.Text.Encoding.UTF8.GetBytes(resultText),
            await File.ReadAllBytesAsync(Path.Combine(repository.Path, "shared.txt")));
        Assert.Equal(string.Empty, (await repository.Git.ExecuteBufferedAsync(
            ["ls-files", "--unmerged"],
            repository.Path)).StandardOutput);
    }

    private static async Task<TestRepository> CreateConflictAsync(
        string current = "current",
        string incoming = "incoming")
    {
        var repository = TestRepository.Create();
        await GitFastImportSnapshotSeeder.SeedDivergentFileChangesAsync(
            repository.Path,
            await repository.GetHeadHashAsync(),
            "shared.txt",
            current,
            incoming);
        await repository.RunGitAsync("reset", "--hard");
        Assert.False((await repository.Service.MergeAsync(
            TestCheckout.At(repository.Path),
            "conflict",
            CancellationToken.None)).IsCompleted);
        return repository;
    }

    private static async Task<GitObjectId> ReadStageIdAsync(TestRepository repository, int stage)
    {
        var entries = await new GitIndexReader().ReadEntriesForPathAsync(
            Path.Combine(repository.Path, ".git"),
            GitObjectFormat.Sha1,
            "shared.txt",
            CancellationToken.None);
        return Assert.Single(entries, entry => entry.Stage == stage).ObjectId;
    }
}
