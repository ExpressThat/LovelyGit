using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.Tags;
using LovelyGit.Tests.Git.Branches;

namespace LovelyGit.Tests.Git.Tags;

public sealed class GitTagCommandServiceFailureTests
{
    [Theory]
    [InlineData("bad tag", "Tag name is not valid")]
    [InlineData("refs/tags/v1", "Tag name is not valid")]
    [InlineData(null, "Tag name is not valid")]
    public async Task CreateTagAsync_InvalidNameDoesNotCreateARef(
        string? tagName,
        string expectedMessage)
    {
        var exception = await AssertInvalidDoesNotMutateAsync(path =>
            CreateService().CreateTagAsync(
                TestCheckout.At(path),
                tagName!,
                new string('1', 40),
                false,
                false,
                null,
                CancellationToken.None));

        Assert.Contains(expectedMessage, exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("abcdef")]
    [InlineData("zzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzz")]
    public async Task CreateTagAsync_InvalidTargetCannotStartGit(string? hash)
    {
        var error = await AssertInvalidDoesNotMutateAsync(path =>
            CreateService().CreateTagAsync(TestCheckout.At(path), "harbor", hash!, false, false, null, default));
        Assert.Contains("Commit hash is not valid", error.Message);
    }

    [Fact]
    public async Task CancelledTagEditsStopBeforeDiscovery()
    {
        using var repository = TemporaryGitRepository.Create();
        var original = repository.HeadCommitHash;
        var git = Path.Combine(repository.Path, ".git");
        RemoteRepositoryTemplate.WriteRef(git, "refs/tags/harbor", original);
        var cancelled = new CancellationToken(canceled: true);
        ResolveSavedCheckout resolve = _ => throw new InvalidOperationException("Started discovery");
        var tags = CreateService();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            tags.DeleteTagAsync(resolve, "harbor", cancelled));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            tags.PushTagAsync(resolve, "origin", "harbor", cancelled));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            tags.DeleteRemoteTagAsync(resolve, "origin", "harbor", cancelled));
        Assert.Equal(original, TagTestRefs.Read(repository.Path)["harbor"]);
        Assert.Equal(original, repository.ReadDefaultBranchHead());
    }

    [Fact]
    public async Task CreateTagAsync_AnnotatedTagRequiresMessageWithoutCreatingARef()
    {
        var exception = await AssertInvalidDoesNotMutateAsync(path =>
            CreateService().CreateTagAsync(
                TestCheckout.At(path),
                "v-missing-message",
                new string('1', 40),
                true,
                false,
                "  ",
                CancellationToken.None));

        Assert.Contains("message is required", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task CreateTagAsync_MissingCommitDoesNotCreateTagOrMoveHead()
    {
        using var repository = TemporaryGitRepository.Create();
        var service = new GitTagCommandService(
            new GitOperationService(repository.GitCliService));

        var exception = await Assert.ThrowsAsync<ArgumentException>(() => service.CreateTagAsync(
            TestCheckout.At(repository.Path),
            "v-missing-commit",
            new string('0', 40),
            false,
            false,
            null,
            CancellationToken.None));

        Assert.Contains("does not exist", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(TagTestRefs.Read(repository.Path));
        Assert.Equal(repository.HeadCommitHash, repository.ReadDefaultBranchHead());
    }

    [Fact]
    public async Task CreateTagAsync_NonCommitObjectDoesNotCreateTagOrMoveHead()
    {
        using var repository = TemporaryGitRepository.Create();
        var blobPath = Path.Combine(repository.Path, "blob.txt");
        await File.WriteAllTextAsync(blobPath, "not a commit");
        var blobHash = (await repository.GitCliService.ExecuteBufferedAsync(
            ["hash-object", "-w", "--", "blob.txt"],
            repository.Path,
            cancellationToken: CancellationToken.None)).StandardOutput.Trim();
        var service = new GitTagCommandService(
            new GitOperationService(repository.GitCliService));

        var exception = await Assert.ThrowsAsync<InvalidDataException>(() => service.CreateTagAsync(
            TestCheckout.At(repository.Path),
            "v-invalid-target",
            blobHash,
            false,
            false,
            null,
            CancellationToken.None));

        Assert.Contains("not a commit", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(TagTestRefs.Read(repository.Path));
        Assert.Equal(repository.HeadCommitHash, repository.ReadDefaultBranchHead());
    }

    [Fact]
    public async Task CreateTagAsync_CancellationDoesNotCreateTagOrMoveHead()
    {
        using var repository = TemporaryGitRepository.Create();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var service = new GitTagCommandService(
            new GitOperationService(repository.GitCliService));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.CreateTagAsync(
            TestCheckout.At(repository.Path),
            "v-cancelled",
            repository.HeadCommitHash,
            false,
            false,
            null,
            cancellation.Token));

        Assert.Empty(TagTestRefs.Read(repository.Path));
        Assert.Equal(repository.HeadCommitHash, repository.ReadDefaultBranchHead());
    }

    [Fact]
    public async Task DeleteTagAsync_MissingTagPreservesExistingTagsAndAllowsRetry()
    {
        using var repository = TemporaryGitRepository.Create();
        var service = new GitTagCommandService(
            new GitOperationService(repository.GitCliService));
        await service.CreateTagAsync(
            TestCheckout.At(repository.Path), "v-keep", repository.HeadCommitHash, false, false, null,
            CancellationToken.None);

        await Assert.ThrowsAsync<GitOperationException>(() => service.DeleteTagAsync(
            TestCheckout.At(repository.Path), "v-missing", CancellationToken.None));

        Assert.Equal(new KeyValuePair<string, string>("v-keep", repository.HeadCommitHash),
            Assert.Single(TagTestRefs.Read(repository.Path)));

        await service.DeleteTagAsync(TestCheckout.At(repository.Path), "v-keep", CancellationToken.None);

        Assert.Empty(TagTestRefs.Read(repository.Path));
    }

    [Fact]
    public async Task PushTagAsync_InvalidRemoteIsRejectedBeforeRepositoryMutation()
    {
        await AssertInvalidDoesNotMutateAsync(path => CreateService().PushTagAsync(
            TestCheckout.At(path),
            "bad remote",
            "v-local",
            CancellationToken.None));
    }

    private static GitTagCommandService CreateService() =>
        new(new GitOperationService(new GitCliService()));

    private static async Task<ArgumentException> AssertInvalidDoesNotMutateAsync(
        Func<string, Task> action)
    {
        var directory = Directory.CreateTempSubdirectory("lovelygit-invalid-tag-command-");
        var sentinel = Path.Combine(directory.FullName, "sentinel.txt");
        await File.WriteAllTextAsync(sentinel, "unchanged");
        try
        {
            var error = await Assert.ThrowsAsync<ArgumentException>(() => action(directory.FullName));
            Assert.Equal("unchanged", await File.ReadAllTextAsync(sentinel));
            Assert.False(Directory.Exists(Path.Combine(directory.FullName, ".git")));
            return error;
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
