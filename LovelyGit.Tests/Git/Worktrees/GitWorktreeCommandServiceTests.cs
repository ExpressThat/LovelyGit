using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Worktrees;
using ExpressThat.LovelyGit.Services.Git.Worktrees;
using LovelyGit.Tests.Git.Branches;

namespace LovelyGit.Tests.Git.Worktrees;

public sealed class GitWorktreeCommandServiceTests
{
    [Fact]
    public void CreateArguments_UsesMeasuredWideCheckoutParallelism()
    {
        var arguments = GitWorktreeCommandService.CreateArguments("C:/linked", "feature/worktree");

        Assert.Equal(
            ["-c", "checkout.workers=8", "worktree", "add", "--", "C:/linked", "feature/worktree"],
            arguments);
    }

    [Fact]
    public async Task CreateLockUnlockAndRemoveAsync_ManagesLinkedWorktree()
    {
        using var repository = TemporaryGitRepository.Create();
        var linkedPath = repository.Path + "-linked";
        var service = CreateService(repository.GitCliService);
        await CreateBranchAsync(repository, "feature/worktree");

        await service.CreateAsync(
            TestCheckout.At(repository.Path), linkedPath, "feature/worktree", CancellationToken.None);
        await service.LockAsync(
            TestCheckout.At(repository.Path), linkedPath, "Portable drive", CancellationToken.None);
        var locked = Assert.Single(await ReadAsync(repository.Path), item => !item.IsCurrent);

        await service.UnlockAsync(TestCheckout.At(repository.Path), linkedPath, CancellationToken.None);
        var unlocked = Assert.Single(await ReadAsync(repository.Path), item => !item.IsCurrent);
        var removedPath = await service.RemoveAsync(
            TestCheckout.At(repository.Path), linkedPath, "ref: refs/heads/feature/worktree", force: false, CancellationToken.None);

        Assert.Equal("feature/worktree", locked.BranchName);
        Assert.True(locked.IsLocked);
        Assert.Equal("Portable drive", locked.LockReason);
        Assert.False(unlocked.IsLocked);
        Assert.Equal(Path.GetFullPath(linkedPath), removedPath);
        Assert.False(Directory.Exists(linkedPath));
        Assert.Single(await ReadAsync(repository.Path));
    }

    [Fact]
    public async Task CreateAsync_RejectsNonEmptyDestinationBeforeRunningGit()
    {
        using var repository = TemporaryGitRepository.Create();
        var linkedPath = repository.Path + "-non-empty";
        Directory.CreateDirectory(linkedPath);
        await File.WriteAllTextAsync(Path.Combine(linkedPath, "keep.txt"), "keep");
        try
        {
            var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                CreateService(repository.GitCliService).CreateAsync(
                    TestCheckout.At(repository.Path),
                    linkedPath,
                    "feature/worktree",
                    CancellationToken.None));

            Assert.Contains("must be empty", exception.Message, StringComparison.OrdinalIgnoreCase);
            Assert.Equal("keep", await File.ReadAllTextAsync(Path.Combine(linkedPath, "keep.txt")));
        }
        finally
        {
            TemporaryGitDirectory.Delete(new DirectoryInfo(linkedPath));
        }
    }

    [Fact]
    public async Task ValidateExistingAsync_ProtectsCurrentWorktree()
    {
        using var repository = TemporaryGitRepository.Create();
        var service = CreateService(repository.GitCliService);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await service.ValidateExistingAsync(
                await TestCheckout.At(repository.Path)(default),
                repository.Path,
                allowCurrent: false,
                CancellationToken.None));

        Assert.Contains("current worktree", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task RelativePathCannotSelectACheckoutFromTheProcessWorkingDirectory()
    {
        using var root = WorkingTree.TemporaryDirectory.Create("lovelygit-relative-");
        InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(root.Path));
        var paths = await TestCheckout.At(root.Path)(default);
        var service = new GitWorktreeCommandService(null!);
        var error = await Assert.ThrowsAsync<ArgumentException>(() =>
            service.ValidateExistingAsync(paths, "linked", true, default));
        Assert.Contains("absolute", error.Message);
        Assert.Single(await ReadAsync(root.Path));
    }

    [Fact]
    public async Task PortableCheckoutCanStillBeLockedAndUnlockedWhileDisconnected()
    {
        using var root = WorkingTree.TemporaryDirectory.Create("lovelygit-portable-");
        var main = Directory.CreateDirectory(Path.Combine(root.Path, "main"));
        var tip = InitializedRepositoryTemplate.CopyInto(main);
        File.WriteAllText(Path.Combine(main.FullName, ".git", "refs", "heads", "portable"), tip + "\n");
        var target = Path.Combine(root.Path, "portable");
        var offline = target + "-offline";
        var resolve = TestCheckout.At(main.FullName);
        var service = CreateService(new GitCliService());
        await service.CreateAsync(resolve, target, "portable", default);
        var marker = Path.Combine((await TestCheckout.At(target)(default)).WorktreeGitDirectory, "locked");
        File.WriteAllText(Path.Combine(target, "local"), "unsaved");
        Directory.Move(target, offline);

        await service.LockAsync(resolve, target, "Portable", default);
        Assert.Equal("Portable", File.ReadAllText(marker).Trim());
        await service.UnlockAsync(resolve, target, default);
        Assert.False(File.Exists(marker));
        Assert.False(Directory.Exists(target));
        Directory.Move(offline, target);
        Assert.Equal("unsaved", File.ReadAllText(Path.Combine(target, "local")));
        Assert.Equal(target, await service.ValidateExistingAsync(await resolve(default), target, true, default));
    }

    private static GitWorktreeCommandService CreateService(GitCliService gitCliService) =>
        new(new GitOperationService(gitCliService));

    private static async Task CreateBranchAsync(
        TemporaryGitRepository repository,
        string branchName) =>
        _ = await repository.GitCliService.ExecuteBufferedAsync(
            ["branch", branchName],
            repository.Path,
            cancellationToken: CancellationToken.None);

    private static async Task<IReadOnlyList<GitWorktree>> ReadAsync(string repositoryPath)
    {
        var paths = await GitRepositoryDiscovery.ResolveRepositoryPathsAsync(
            repositoryPath,
            CancellationToken.None);
        return await GitWorktreeReader.ReadAsync(
            paths.GitDirectory,
            paths.WorkTreeDirectory,
            CancellationToken.None);
    }
}
