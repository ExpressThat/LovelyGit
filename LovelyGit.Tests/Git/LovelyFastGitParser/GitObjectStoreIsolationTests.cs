using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using LovelyGit.Tests.Git.WorkingTree;

namespace LovelyGit.Tests.Git.LovelyFastGitParser;

public sealed class GitObjectStoreIsolationTests
{
    [Theory]
    [InlineData("normal")]
    [InlineData("uncached")]
    [InlineData("transient")]
    public async Task ObjectInAnotherRepositoryCannotSatisfyALocalRead(string mode)
    {
        using var first = TemporaryDirectory.Create("lovelygit-cache-source-");
        using var second = TemporaryDirectory.Create("lovelygit-cache-target-");
        var initial = InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(first.Path));
        InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(second.Path));
        var id = GitObjectId.Parse(initial);
        File.Delete(LooseObject(second.Path, id));

        using var source = Open(first.Path);
        using var target = Open(second.Path);
        var commit = await source.ReadObjectAsync(id, CancellationToken.None);
        var repeated = await source.ReadObjectAsync(id, CancellationToken.None);
        Assert.Same(commit.Data, repeated.Data);
        Assert.True(GitObjectStore.IsSharedObjectCached(id));

        var failure = await Assert.ThrowsAsync<FileNotFoundException>(() => ReadAsync(target, id, mode));
        Assert.Contains(initial, failure.Message);
        Assert.False(File.Exists(LooseObject(second.Path, id)));
        Assert.Equal(initial, File.ReadAllText(Path.Combine(second.Path, ".git", "refs", "heads", "main")).Trim());
    }

    [Fact]
    public async Task DetailsCannotBorrowTheSelectedCommitFromAnotherRepository()
    {
        using var first = TemporaryDirectory.Create("lovelygit-details-source-");
        using var second = TemporaryDirectory.Create("lovelygit-details-target-");
        var id = GitObjectId.Parse(InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(first.Path)));
        InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(second.Path));
        File.Delete(LooseObject(second.Path, id));

        using var source = await LovelyGitRepository.OpenAsync(first.Path, CancellationToken.None);
        await source.GetGraphCommitAsync(id, CancellationToken.None);
        using var target = await LovelyGitRepository.OpenAsync(second.Path, CancellationToken.None);
        await Assert.ThrowsAsync<FileNotFoundException>(() => target.GetCommitAsync(id, CancellationToken.None));
        Assert.False(File.Exists(LooseObject(second.Path, id)));
    }

    [Fact]
    public async Task DiffReadersReuseBlobsInsideOneDatabaseOnly()
    {
        using var first = TemporaryDirectory.Create("lovelygit-blob-cache-source-");
        using var second = TemporaryDirectory.Create("lovelygit-blob-cache-target-");
        InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(first.Path));
        InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(second.Path));
        File.WriteAllText(Path.Combine(first.Path, "example.txt"), "example from the first worktree");
        var hash = await GitTestProcess.RunAsync(first.Path, "hash-object", "-w", "example.txt");
        var id = GitObjectId.Parse(hash.Trim());

        using var source = Open(first.Path);
        using var nextView = Open(first.Path);
        using var unrelated = Open(second.Path);
        var firstRead = await source.ReadObjectAsync(id, CancellationToken.None);
        var nextRead = await nextView.ReadObjectAsync(id, CancellationToken.None);

        Assert.Same(firstRead.Data, nextRead.Data);
        await Assert.ThrowsAsync<FileNotFoundException>(() => unrelated.ReadObjectAsync(id, CancellationToken.None));
        Assert.False(File.Exists(LooseObject(second.Path,id)));
    }

    [Fact]
    public async Task ReopeningTheSamePathCannotResurrectAnObjectAndRetryCanSeeItsRestoration()
    {
        using var folder = TemporaryDirectory.Create("lovelygit-cache-reopen-");
        var id = GitObjectId.Parse(InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(folder.Path)));
        var path = LooseObject(folder.Path, id);
        var original = File.ReadAllBytes(path);
        using (var source = Open(folder.Path))
        {
            await source.ReadObjectAsync(id, CancellationToken.None);
        }

        File.Delete(path);
        using var reopened = Open(folder.Path);
        await Assert.ThrowsAsync<FileNotFoundException>(
            () => reopened.ReadObjectAsync(id, CancellationToken.None));
        File.WriteAllBytes(path, original);
        reopened.ClearObjectCaches();
        var restored = await reopened.ReadObjectAsync(id, CancellationToken.None);
        Assert.Equal(GitObjectKind.Commit, restored.Kind);

        File.WriteAllBytes(path, [0, 0, 0]);
        reopened.ClearObjectCaches();
        await Assert.ThrowsAsync<InvalidDataException>(
            () => reopened.ReadObjectAsync(id, CancellationToken.None));
    }

    private static Task<GitObjectData> ReadAsync(GitObjectStore store, GitObjectId id, string mode) =>
        mode switch
        {
            "uncached" => store.ReadObjectWithoutCachingAsync(id, CancellationToken.None).AsTask(),
            "transient" => store.ReadObjectWithTransientPackCacheAsync(id, CancellationToken.None).AsTask(),
            _ => store.ReadObjectAsync(id, CancellationToken.None)
        };

    private static GitObjectStore Open(string path) => new(Path.Combine(path, ".git"), GitObjectFormat.Sha1);

    private static string LooseObject(string path, GitObjectId id) =>
        Path.Combine(path, ".git", "objects", id.Value[..2], id.Value[2..]);
}
