using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using ExpressThat.LovelyGit.Services.Git.WorkingTree.Models;

namespace LovelyGit.Tests.Git.WorkingTree;

public sealed class WorkingTreePagedStatusServiceTests
{
    [Fact]
    public async Task GetPageAsync_PagesExactGroupsWithoutMaterializingTheFullList()
    {
        using var directory = TemporaryDirectory.Create("lovelygit-paged-status-");
        await SeedRepositoryAsync(directory.Path);
        using var service = new WorkingTreePagedStatusService(new GitCliService());

        var firstWorking = await service.GetPageAsync(
            directory.Path, null, WorkingTreePageGroup.Working, 0, 2, CancellationToken.None);
        var secondWorking = await service.GetPageAsync(
            directory.Path,
            firstWorking.SnapshotId,
            WorkingTreePageGroup.Working,
            2,
            2,
            CancellationToken.None);
        var staged = await service.GetPageAsync(
            directory.Path,
            firstWorking.SnapshotId,
            WorkingTreePageGroup.Staged,
            0,
            10,
            CancellationToken.None);

        Assert.Equal(4, firstWorking.WorkingCount);
        Assert.Equal(3, firstWorking.StagedCount);
        Assert.Equal(["both.txt", "unstaged.txt"], firstWorking.Files.Select(file => file.Path));
        Assert.Equal(["a-untracked.txt", "z-untracked.txt"], secondWorking.Files.Select(file => file.Path));
        Assert.Equal(
            ["both.txt", "renamed.txt", "staged.txt"],
            staged.Files.Select(file => file.Path));
        var rename = staged.Files[1];
        Assert.Equal("old-name.txt", rename.OldPath);
        Assert.Equal("Renamed", rename.Status);
    }

    [Fact]
    public async Task GetPageAsync_RejectsStaleAndCrossRepositorySnapshots()
    {
        using var first = TemporaryDirectory.Create("lovelygit-paged-status-first-");
        using var second = TemporaryDirectory.Create("lovelygit-paged-status-second-");
        InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(first.Path));
        InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(second.Path));
        using var service = new WorkingTreePagedStatusService(new GitCliService());
        var original = await service.GetPageAsync(
            first.Path, null, WorkingTreePageGroup.Working, 0, 10, CancellationToken.None);

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.GetPageAsync(
            second.Path,
            original.SnapshotId,
            WorkingTreePageGroup.Working,
            0,
            10,
            CancellationToken.None));
        _ = await service.GetPageAsync(
            first.Path, null, WorkingTreePageGroup.Working, 0, 10, CancellationToken.None);
        var stale = await Assert.ThrowsAsync<InvalidOperationException>(() => service.GetPageAsync(
            first.Path,
            original.SnapshotId,
            WorkingTreePageGroup.Working,
            0,
            10,
            CancellationToken.None));
        Assert.Contains("stale", stale.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(-1, 10)]
    [InlineData(0, 0)]
    [InlineData(0, WorkingTreePagedStatusService.MaximumPageSize + 1)]
    public async Task GetPageAsync_RejectsInvalidBoundsBeforeRepositoryAccess(int offset, int limit)
    {
        using var service = new WorkingTreePagedStatusService(new GitCliService());

        await Assert.ThrowsAnyAsync<ArgumentOutOfRangeException>(() => service.GetPageAsync(
            "missing-repository",
            null,
            WorkingTreePageGroup.Working,
            offset,
            limit,
            CancellationToken.None));
    }

    [Fact]
    public async Task GetPageAsync_PreCanceledRequestDoesNotRunGit()
    {
        using var service = new WorkingTreePagedStatusService(new GitCliService());
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.GetPageAsync(
            "missing-repository",
            null,
            WorkingTreePageGroup.Working,
            0,
            10,
            cancellation.Token));
    }

    [Fact]
    public async Task GetPageAsync_EvictsTheLeastRecentlyUsedRepositorySnapshot()
    {
        var directories = Enumerable.Range(0, WorkingTreePagedStatusService.MaximumRetainedSnapshots + 1)
            .Select(index => TemporaryDirectory.Create($"lovelygit-paged-lru-{index}-"))
            .ToArray();
        try
        {
            foreach (var directory in directories)
                InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(directory.Path));
            using var service = new WorkingTreePagedStatusService(new GitCliService());
            var first = await service.GetPageAsync(
                directories[0].Path, null, WorkingTreePageGroup.Working, 0, 1, CancellationToken.None);
            foreach (var directory in directories.Skip(1))
                _ = await service.GetPageAsync(
                    directory.Path, null, WorkingTreePageGroup.Working, 0, 1, CancellationToken.None);

            var stale = await Assert.ThrowsAsync<InvalidOperationException>(() => service.GetPageAsync(
                directories[0].Path,
                first.SnapshotId,
                WorkingTreePageGroup.Working,
                0,
                1,
                CancellationToken.None));
            Assert.Contains("stale", stale.Message, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            foreach (var directory in directories) directory.Dispose();
        }
    }

    private static async Task SeedRepositoryAsync(string path)
    {
        InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(path));
        await File.WriteAllTextAsync(Path.Combine(path, "both.txt"), "base");
        await File.WriteAllTextAsync(Path.Combine(path, "old-name.txt"), "rename");
        await File.WriteAllTextAsync(Path.Combine(path, "staged.txt"), "base");
        await File.WriteAllTextAsync(Path.Combine(path, "unstaged.txt"), "base");
        var git = new GitCliService();
        await git.ExecuteBufferedAsync(["add", "-A"], path);
        await git.ExecuteBufferedAsync(["commit", "-m", "Tracked files"], path);
        await File.WriteAllTextAsync(Path.Combine(path, "both.txt"), "staged");
        await File.WriteAllTextAsync(Path.Combine(path, "staged.txt"), "staged");
        await git.ExecuteBufferedAsync(["add", "both.txt", "staged.txt"], path);
        await File.WriteAllTextAsync(Path.Combine(path, "both.txt"), "working");
        await File.WriteAllTextAsync(Path.Combine(path, "unstaged.txt"), "working");
        await git.ExecuteBufferedAsync(["mv", "old-name.txt", "renamed.txt"], path);
        await File.WriteAllTextAsync(Path.Combine(path, "a-untracked.txt"), "new");
        await File.WriteAllTextAsync(Path.Combine(path, "z-untracked.txt"), "new");
    }
}
