using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;

namespace LovelyGit.Tests.Git.WorkingTree;

public sealed class WorkingTreeStatParityTests
{
    private static readonly DateTime Original = new(2021, 1, 2, 3, 4, 5, 125, DateTimeKind.Utc);
    private static readonly RepositoryTemplate<bool> Template = new("lovelygit-stat-seed-", Seed);

    [Theory]
    [InlineData("edit", 500, true)]
    [InlineData("base", 3000, false)]
    [InlineData("edit", 3000, true)]
    [InlineData("base", 0, false)]
    [InlineData("edit", 0, true)]
    public async Task StatusChecksContentsWhenSizeAloneIsAmbiguous(
        string contents, int offsetMilliseconds, bool modified)
    {
        using var root = CreateCopy();
        var path = Path.Combine(root.Path, "sample.txt");
        File.WriteAllText(path, contents);
        File.SetLastWriteTimeUtc(path, Original.AddMilliseconds(offsetMilliseconds));
        var index = Path.Combine(root.Path, ".git", "index");
        // A save in the same timestamp window as the index must trigger a content check.
        if (offsetMilliseconds < 1000) File.SetLastWriteTimeUtc(index, Original);
        var before = File.ReadAllBytes(index);
        var git = await GitTestProcess.RunAsync(root.Path, "--no-optional-locks", "status", "--porcelain=v1", "-z");
        Assert.Equal(modified ? " M sample.txt\0" : "", git);

        var service = new WorkingTreeStatusListService(new GitCliService());
        foreach (var trackedOnly in new[] { true, false })
        {
            var status = await service.GetChangesAsync(root.Path, trackedOnly, CancellationToken.None);
            Assert.Equal(modified ? 1 : 0, status.TotalCount);
            if (modified)
            {
                var file = Assert.Single(status.Unstaged);
                Assert.Equal("sample.txt", file.Path);
                Assert.Equal("Modified", file.Status);
            }
        }

        Assert.Equal(before, File.ReadAllBytes(index));
        Assert.Equal(contents, File.ReadAllText(path));
    }

    [Fact]
    public async Task StatusReportsAddIntentAsAnUnstagedAddition()
    {
        using var root = CreateCopy();
        File.WriteAllText(Path.Combine(root.Path, "new.txt"), "new");
        await GitTestProcess.RunAsync(root.Path, "add", "--intent-to-add", "new.txt");
        var result = await new WorkingTreeStatusListService(new GitCliService())
            .GetChangesAsync(root.Path, CancellationToken.None);

        Assert.Empty(result.Staged);
        Assert.Empty(result.Untracked);
        var file = Assert.Single(result.Unstaged);
        Assert.Equal("new.txt", file.Path);
        Assert.Equal("Added", file.Status);
    }

    [Fact]
    public async Task StatusListsStagedFilesBeforeTheFirstCommit()
    {
        using var root = TemporaryDirectory.Create("lovelygit-unborn-");
        InitializedRepositoryTemplate.InitializeEmpty(new GitCliService(), new DirectoryInfo(root.Path), "main");
        File.WriteAllText(Path.Combine(root.Path, "first.txt"), "new");
        await GitTestProcess.RunAsync(root.Path, "add", "first.txt");

        var result = await new WorkingTreeStatusListService(new GitCliService())
            .GetChangesAsync(root.Path, CancellationToken.None);

        Assert.Empty(result.Untracked);
        Assert.Empty(result.Unstaged);
        var file = Assert.Single(result.Staged);
        Assert.Equal("first.txt", file.Path);
        Assert.Equal("Added", file.Status);
        Assert.False(File.Exists(Path.Combine(root.Path, ".git", "refs", "heads", "main")));
    }

    [Fact]
    public async Task AssumeUnchangedSuppressesEditsWithoutTreatingTheFileAsUntracked()
    {
        using var root = CreateCopy();
        await GitTestProcess.RunAsync(root.Path, "update-index", "--assume-unchanged", "sample.txt");
        File.WriteAllText(Path.Combine(root.Path, "sample.txt"), "longer text");
        var status = await new WorkingTreeStatusListService(new GitCliService())
            .GetChangesAsync(root.Path, CancellationToken.None);
        Assert.True(status.IsComplete);
        Assert.Equal(0, status.TotalCount);
    }

    [Fact]
    public async Task GitlinkStatusNeverShowsTheNestedCheckoutAsDeletedOrExposesItsFiles()
    {
        using var root = CreateCopy();
        var child = Directory.CreateDirectory(Path.Combine(root.Path, "child"));
        var head = InitializedRepositoryTemplate.CopyInto(child);
        await GitTestProcess.RunAsync(root.Path, "update-index", "--add", "--cacheinfo", $"160000,{head},child");
        var service = new WorkingTreeStatusListService(new GitCliService());
        var clean = await service.GetChangesAsync(root.Path, CancellationToken.None);

        Assert.Empty(clean.Untracked);
        Assert.Empty(clean.Unstaged);
        Assert.Equal("child", Assert.Single(clean.Staged).Path);

        File.WriteAllText(Path.Combine(child.FullName, "local.txt"), "local");
        var dirty = await service.GetChangesAsync(root.Path, CancellationToken.None);
        Assert.Empty(dirty.Untracked);
        var change = Assert.Single(dirty.Unstaged);
        Assert.Equal("child", change.Path);
        Assert.Equal("Modified", change.Status);
    }

    [Fact]
    public async Task CancellationLeavesIndexAndEditedFileUntouched()
    {
        using var root = CreateCopy();
        var path = Path.Combine(root.Path, "sample.txt");
        File.WriteAllText(path, "edit");
        var index = Path.Combine(root.Path, ".git", "index");
        var before = File.ReadAllBytes(index);
        var service = new WorkingTreeStatusListService(new GitCliService());
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            service.GetChangesAsync(root.Path, new CancellationToken(canceled: true)));

        Assert.Equal(before, File.ReadAllBytes(index));
        Assert.Equal("edit", File.ReadAllText(path));
        Assert.Equal("sample.txt", Assert.Single(
            (await service.GetChangesAsync(root.Path, CancellationToken.None)).Unstaged).Path);
    }

    [Fact]
    public async Task SplitIndexKeepsSharedTrackedPathsOutOfTheUntrackedList()
    {
        using var root = CreateCopy();
        await GitTestProcess.RunAsync(root.Path, "update-index", "--split-index");
        var path = Path.Combine(root.Path, "sample.txt");
        File.WriteAllText(path, "updated");
        File.WriteAllText(Path.Combine(root.Path, "local.txt"), "local");
        var status = await new WorkingTreeStatusListService(new GitCliService())
            .GetChangesAsync(root.Path, CancellationToken.None);
        Assert.Equal("sample.txt", Assert.Single(status.Unstaged).Path);
        Assert.Equal("local.txt", Assert.Single(status.Untracked).Path);
        Assert.Empty(status.Staged);
        Assert.Equal("updated", File.ReadAllText(path));
    }

    [Theory]
    [InlineData("base", null)]
    [InlineData("longer content", "Modified")]
    [InlineData(null, "Deleted")]
    public async Task ClearMetadataCasesStayNative(string? contents, string? expectedStatus)
    {
        using var root = CreateCopy();
        var path = Path.Combine(root.Path, "sample.txt");
        if (contents == null)
        {
            File.Delete(path);
        }
        else
        {
            File.WriteAllText(path, contents);
            File.SetLastWriteTimeUtc(path, Original);
        }

        var scan = await new GitIndexStatusScanner().ScanAsync(
            Path.Combine(root.Path, ".git"), root.Path, GitObjectFormat.Sha1, CancellationToken.None);

        Assert.False(scan.RequiresGitStatus);
        Assert.Contains("sample.txt", scan.RootTrackedFiles);
        if (expectedStatus == null)
        {
            Assert.Equal(0, scan.Response.TotalCount);
        }
        else
        {
            var file = Assert.Single(scan.Response.Unstaged);
            Assert.Equal("sample.txt", file.Path);
            Assert.Equal(expectedStatus, file.Status);
        }
    }

    private static TemporaryDirectory CreateCopy()
    {
        var directory = TemporaryDirectory.Create("lovelygit-stat-");
        Template.CopyInto(new DirectoryInfo(directory.Path));
        return directory;
    }

    private static bool Seed(DirectoryInfo directory)
    {
        InitializedRepositoryTemplate.CopyInto(directory);
        var path = Path.Combine(directory.FullName, "sample.txt");
        File.WriteAllText(path, "base");
        File.SetLastWriteTimeUtc(path, Original);
        GitTestProcess.RunAsync(directory.FullName, "add", "sample.txt").GetAwaiter().GetResult();
        GitTestProcess.RunAsync(directory.FullName, "commit", "-m", "seed").GetAwaiter().GetResult();
        return true;
    }
}
