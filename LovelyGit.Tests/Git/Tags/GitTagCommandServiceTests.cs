using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.Tags;
using LovelyGit.Tests.Git.Branches;
using LovelyGit.Tests.Git.Cli;

namespace LovelyGit.Tests.Git.Tags;

public sealed class GitTagCommandServiceTests
{
    [Fact]
    public async Task CreateTagAsync_CreatesTagAtCommit()
    {
        using var repository = TemporaryGitRepository.Create();
        var tagService = new GitTagCommandService(new GitOperationService(repository.GitCliService));

        await tagService.CreateTagAsync(
            TestCheckout.At(repository.Path),
            "v-test-create-tag",
            repository.HeadCommitHash,
            isAnnotated: false,
            sign: false,
            message: string.Empty,
            CancellationToken.None);

        Assert.Equal(repository.HeadCommitHash, TagTestRefs.Read(repository.Path)["v-test-create-tag"]);
    }

    [Fact]
    public async Task CreateTagAsync_CreatesAnnotatedTagAtCommit()
    {
        using var repository = TemporaryGitRepository.Create();
        var tagService = new GitTagCommandService(new GitOperationService(repository.GitCliService));

        await tagService.CreateTagAsync(
            TestCheckout.At(repository.Path),
            "v-test-annotated-tag",
            repository.HeadCommitHash,
            isAnnotated: true,
            sign: false,
            message: "LovelyGit annotated tag",
            CancellationToken.None);

        var tag = await repository.GitCliService.ExecuteBufferedAsync(
            ["cat-file", "tag", "refs/tags/v-test-annotated-tag"], repository.Path);
        Assert.StartsWith($"object {repository.HeadCommitHash}\ntype commit\ntag v-test-annotated-tag\n",
            tag.StandardOutput.ReplaceLineEndings("\n"));
        Assert.Contains("LovelyGit annotated tag", tag.StandardOutput);
    }

    [Fact]
    public async Task DeleteTagAsync_DeletesLocalTag()
    {
        using var repository = TemporaryGitRepository.Create();
        var tagService = new GitTagCommandService(new GitOperationService(repository.GitCliService));
        await tagService.CreateTagAsync(
            TestCheckout.At(repository.Path),
            "v-test-delete-tag",
            repository.HeadCommitHash,
            isAnnotated: false,
            sign: false,
            message: string.Empty,
            CancellationToken.None);

        Assert.Equal(repository.HeadCommitHash, TagTestRefs.Read(repository.Path)["v-test-delete-tag"]);
        await tagService.DeleteTagAsync(
            TestCheckout.At(repository.Path),
            "v-test-delete-tag",
            CancellationToken.None);

        Assert.Empty(TagTestRefs.Read(repository.Path));
    }

    [Fact]
    public async Task PushTagAsync_PushesTagToRemote()
    {
        using var repository = TemporaryRemoteGitRepository.CreateForRefTransfers();
        var tagService = new GitTagCommandService(new GitOperationService(repository.GitCliService));
        var head = repository.Head(repository.ClonePath);
        var checkout = TestCheckout.At(repository.ClonePath);
        var target = repository.CreateBareRemoteCopy("release", "release-only");
        repository.AddRemoteConfig("lovelygit-test", target);
        await tagService.CreateTagAsync(
            checkout,
            "v-test-push-tag",
            head,
            isAnnotated: false,
            sign: false,
            message: string.Empty,
            CancellationToken.None);

        await tagService.PushTagAsync(
            checkout,
            "lovelygit-test",
            "v-test-push-tag",
            CancellationToken.None);

        Assert.Equal(head, TagTestRefs.Read(target)["v-test-push-tag"]);
        Assert.Empty(TagTestRefs.Read(repository.BarePath));
    }

    [Fact]
    public async Task DeleteRemoteTagAsync_DeletesRemoteTagAndPreservesLocalTag()
    {
        using var repository = TemporaryRemoteGitRepository.CreateForRefTransfers();
        var tagService = new GitTagCommandService(new GitOperationService(repository.GitCliService));
        var head = repository.Head(repository.ClonePath);
        var checkout = TestCheckout.At(repository.ClonePath);
        var target = repository.CreateBareRemoteCopy("release", "release-only");
        repository.AddRemoteConfig("lovelygit-test", target);
        await tagService.CreateTagAsync(
            checkout,
            "v-test-remote-delete",
            head,
            false,
            false,
            null,
            CancellationToken.None);
        await tagService.PushTagAsync(
            checkout,
            "lovelygit-test",
            "v-test-remote-delete",
            CancellationToken.None);

        Assert.Equal(head, TagTestRefs.Read(target)["v-test-remote-delete"]);
        await tagService.DeleteRemoteTagAsync(
            checkout,
            "lovelygit-test",
            "v-test-remote-delete",
            CancellationToken.None);

        Assert.Empty(TagTestRefs.Read(target));
        Assert.Empty(TagTestRefs.Read(repository.BarePath));
        Assert.Equal(head, TagTestRefs.Read(repository.ClonePath)["v-test-remote-delete"]);
    }

    [Theory]
    [InlineData("bad remote", "v-test")]
    [InlineData("origin", "bad tag")]
    public async Task DeleteRemoteTagAsync_InvalidInputDoesNotMutateRepository(
        string remoteName,
        string tagName)
    {
        var directory = Directory.CreateTempSubdirectory("lovelygit-invalid-remote-tag-");
        var sentinel = Path.Combine(directory.FullName, "sentinel.txt");
        await File.WriteAllTextAsync(sentinel, "unchanged");

        try
        {
            var service = new GitTagCommandService(
                new GitOperationService(new GitCliService()));
            await Assert.ThrowsAsync<ArgumentException>(() => service.DeleteRemoteTagAsync(
                TestCheckout.At(directory.FullName),
                remoteName,
                tagName,
                CancellationToken.None));

            Assert.Equal("unchanged", await File.ReadAllTextAsync(sentinel));
            Assert.False(Directory.Exists(Path.Combine(directory.FullName, ".git")));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

}
