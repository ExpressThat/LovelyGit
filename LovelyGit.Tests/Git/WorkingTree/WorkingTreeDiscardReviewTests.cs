using System.Diagnostics;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using ExpressThat.LovelyGit.Services.Git.WorkingTree.Models;
using Xunit.Abstractions;

namespace LovelyGit.Tests.Git.WorkingTree;

public sealed class WorkingTreeDiscardReviewTests(ITestOutputHelper output)
{
    private static readonly RepositoryTemplate<string> Template = new(
        "lovelygit-discard-review-template-",
        directory =>
        {
            InitializedRepositoryTemplate.CopyInto(directory);
            File.WriteAllText(Path.Combine(directory.FullName, "tracked.txt"), "base");
            var git = new GitCliService();
            git.ExecuteBufferedAsync(["add", "tracked.txt"], directory.FullName).GetAwaiter().GetResult();
            git.ExecuteBufferedAsync(["commit", "-m", "Seed"], directory.FullName).GetAwaiter().GetResult();
            return File.ReadAllText(Path.Combine(directory.FullName, ".git", "refs", "heads", "main"));
        });

    private static WorkingTreeChangedFile[] Selection() =>
    [
        new() { Group = WorkingTreeChangeGroup.Unstaged, Path = "tracked.txt" },
        new() { Group = WorkingTreeChangeGroup.Untracked, Path = "extra.txt" },
    ];

    [Theory]
    [InlineData("tracked.txt")]
    [InlineData("extra.txt")]
    public async Task SameLengthEditAfterReviewProtectsTheEntireSelection(string changed)
    {
        using var directory = TemporaryDirectory.Create("lovelygit-discard-edited-");
        var root = directory.Path;
        var head = Setup(root);
        var files = Selection();
        var service = new WorkingTreeIndexService(new GitCliService());
        var target = Path.Combine(root, changed);
        var review = await WorkingTreeIndexService.ReviewDiscardAsync(TestCheckout.At(root), files, CancellationToken.None);
        var stamp = File.GetLastWriteTimeUtc(target);
        File.WriteAllText(target, "late");
        File.SetLastWriteTimeUtc(target, stamp);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.DiscardChangesAsync(TestCheckout.At(root), files, CancellationToken.None, review));

        Assert.Contains("changed", error.Message);
        Assert.Equal("late", File.ReadAllText(target));
        Assert.Equal("edit", File.ReadAllText(Path.Combine(root, changed == "extra.txt" ? "tracked.txt" : "extra.txt")));
        Assert.Equal(head, File.ReadAllText(Path.Combine(root, ".git", "refs", "heads", "main")));
    }

    [Theory]
    [InlineData("index")]
    [InlineData("other path")]
    [InlineData("other selection")]
    [InlineData("no review")]
    [InlineData("different branch")]
    public async Task ReviewCannotBeReusedAfterStateChanges(string change)
    {
        using var directory = TemporaryDirectory.Create("lovelygit-discard-stale-");
        using var other = TemporaryDirectory.Create("lovelygit-discard-other-");
        var root = directory.Path;
        Setup(root);
        var files = Selection();
        var service = new WorkingTreeIndexService(new GitCliService());
        var review = await WorkingTreeIndexService.ReviewDiscardAsync(TestCheckout.At(root), files, CancellationToken.None);
        switch (change)
        {
            case "index":
                await service.StageAsync(root, ["extra.txt"], false, CancellationToken.None);
                break;
            case "other path":
                root = other.Path;
                Setup(root);
                break;
            case "other selection":
                files = [files[1]];
                break;
            case "different branch":
                File.WriteAllText(Path.Combine(root, ".git", "HEAD"), "ref: refs/heads/new\n");
                break;
            case "no review":
                review = null;
                break;
        }
        var index = Path.Combine(root, ".git", "index");
        var before = File.ReadAllBytes(index);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.DiscardChangesAsync(TestCheckout.At(root), files, CancellationToken.None, review));

        Assert.Contains("review", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(before, File.ReadAllBytes(index));
        Assert.Equal("edit", File.ReadAllText(Path.Combine(root, "tracked.txt")));
        Assert.Equal("edit", File.ReadAllText(Path.Combine(root, "extra.txt")));
    }

    [Fact]
    public async Task DeletedTrackedFileCanBeRestoredOnlyIfItStaysDeleted()
    {
        using var directory = TemporaryDirectory.Create("lovelygit-discard-deleted-");
        var root = directory.Path;
        Setup(root);
        var target = Path.Combine(root, "tracked.txt");
        File.Delete(target);
        var files = Selection();
        var service = new WorkingTreeIndexService(new GitCliService());
        var review = await WorkingTreeIndexService.ReviewDiscardAsync(TestCheckout.At(root), files, CancellationToken.None);
        File.WriteAllText(target, "restored");

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.DiscardChangesAsync(TestCheckout.At(root), files, CancellationToken.None, review));
        Assert.Contains("changed", error.Message);
        Assert.Equal("restored", File.ReadAllText(target));
        Assert.Equal("edit", File.ReadAllText(Path.Combine(root, "extra.txt")));

        File.Delete(target);
        var next = await WorkingTreeIndexService.ReviewDiscardAsync(TestCheckout.At(root), files, CancellationToken.None);
        await service.DiscardChangesAsync(TestCheckout.At(root), files, CancellationToken.None, next);
        Assert.Equal("base", File.ReadAllText(target));
        Assert.False(File.Exists(Path.Combine(root, "extra.txt")));
    }

    [Fact]
    public async Task UntrackedCheckCanDetectASaveBetweenRestoreAndClean()
    {
        using var directory = TemporaryDirectory.Create("lovelygit-discard-changed-");
        var root = directory.Path;
        Setup(root);
        var paths = await GitRepositoryDiscovery
            .ResolveRepositoryPathsAsync(root, CancellationToken.None);
        var selected = await WorkingTreeDiscardReview.CaptureAsync(
            paths, ["tracked.txt"], ["extra.txt"], CancellationToken.None);
        File.WriteAllText(Path.Combine(root, "extra.txt"), "a later save");
        var remaining = await WorkingTreeDiscardReview.CaptureAsync(
            paths, [], ["extra.txt"], CancellationToken.None, afterRestore: true);
        Assert.NotEqual(selected.Untracked, remaining.Untracked);
        Assert.Equal("a later save", File.ReadAllText(Path.Combine(root, "extra.txt")));
    }

    [Fact]
    public async Task PartialDiscardReportsWhichFilesWereRestoredWhenGitLeavesAnIgnoredFile()
    {
        using var directory = TemporaryDirectory.Create("lovelygit-discard-ignored-");
        var root = directory.Path;
        Setup(root);
        var files = Selection();
        var service = new WorkingTreeIndexService(new GitCliService());
        var review = await WorkingTreeIndexService.ReviewDiscardAsync(TestCheckout.At(root), files, CancellationToken.None);
        File.WriteAllText(Path.Combine(root, ".gitignore"), "extra.txt\n");
        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.DiscardChangesAsync(TestCheckout.At(root), files, CancellationToken.None, review));
        Assert.Contains("Tracked files were restored", failure.Message);
        Assert.Contains("Git left selected files in place", failure.Message);
        Assert.Equal("base", File.ReadAllText(Path.Combine(root, "tracked.txt")));
        Assert.Equal("edit", File.ReadAllText(Path.Combine(root, "extra.txt")));
    }

    [Fact]
    public async Task MissingGitMetadataBlocksReviewWithoutChangingFiles()
    {
        using var directory = TemporaryDirectory.Create("lovelygit-discard-offline-");
        var root = directory.Path;
        Setup(root);
        Directory.Move(Path.Combine(root, ".git", "objects"), Path.Combine(root, "offline"));
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            WorkingTreeIndexService.ReviewDiscardAsync(TestCheckout.At(root), Selection(), CancellationToken.None));
        Assert.Contains("unavailable", error.Message);
        Assert.Equal("edit", File.ReadAllText(Path.Combine(root, "tracked.txt")));
        Assert.Equal("edit", File.ReadAllText(Path.Combine(root, "extra.txt")));
    }

    [Fact]
    public async Task ReviewIncludesTheFinalByteBeyondThePooledBuffer()
    {
        using var directory = TemporaryDirectory.Create("lovelygit-discard-stream-");
        var root = directory.Path;
        Setup(root);
        var file = Path.Combine(root, "extra.txt");
        const int size = 8 * 1024 * 1024 + 1;
        using (var stream = File.Create(file)) stream.SetLength(size);
        var files = Selection();
        var start = Stopwatch.GetTimestamp();
        var review = await WorkingTreeIndexService.ReviewDiscardAsync(TestCheckout.At(root), files, CancellationToken.None);
        output.WriteLine($"Discard review of {size} bytes plus tracked edit: {Stopwatch.GetElapsedTime(start).TotalMilliseconds:F2} ms");
        using (var stream = File.OpenWrite(file))
        {
            stream.Position = size - 1;
            stream.WriteByte(1);
        }
        var service = new WorkingTreeIndexService(new GitCliService());
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.DiscardChangesAsync(TestCheckout.At(root), files, CancellationToken.None, review));
        Assert.Contains("changed", error.Message);
        Assert.Equal("edit", File.ReadAllText(Path.Combine(root, "tracked.txt")));
        using var saved = File.OpenRead(file);
        saved.Position = size - 1;
        Assert.Equal(1, saved.ReadByte());
    }

    private static string Setup(string root)
    {
        var head = Template.CopyInto(new DirectoryInfo(root));
        File.WriteAllText(Path.Combine(root, "tracked.txt"), "edit");
        File.WriteAllText(Path.Combine(root, "extra.txt"), "edit");
        return head;
    }
}
