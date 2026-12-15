using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using ExpressThat.LovelyGit.Services.Git.WorkingTree.Models;

namespace LovelyGit.Tests.Git.WorkingTree;

public sealed class WorkingTreeSelectionTests
{
    private const string Selected = "report[1].txt";
    private const string Neighbor = "report1.txt";
    private static readonly RepositoryTemplate<string> Tracked = new(
        "lovelygit-selection-template-",
        directory =>
        {
            InitializedRepositoryTemplate.CopyInto(directory);
            WritePair(directory.FullName, "base");
            var git = new GitCliService();
            git.ExecuteBufferedAsync(["add", "-A"], directory.FullName).GetAwaiter().GetResult();
            git.ExecuteBufferedAsync(["commit", "-m", "Reports"], directory.FullName).GetAwaiter().GetResult();
            return File.ReadAllText(Path.Combine(directory.FullName, ".git", "refs", "heads", "main"));
        });

    private readonly GitCliService _git = new();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DiscardOnlyTouchesTheExactFile(bool tracked)
    {
        using var folder = TemporaryDirectory.Create("lovelygit-discard-literal-");
        var root = folder.Path;
        if (tracked) Tracked.CopyInto(new DirectoryInfo(root));
        else InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(root));
        WritePair(root, "edited");
        var group = tracked ? WorkingTreeChangeGroup.Unstaged : WorkingTreeChangeGroup.Untracked;
        var files = new[] { FileChange(Selected, group) };
        var review = await WorkingTreeIndexService.ReviewDiscardAsync(TestCheckout.At(root), files, CancellationToken.None);
        await new WorkingTreeIndexService(_git).DiscardChangesAsync(TestCheckout.At(root), files, CancellationToken.None, review);

        Assert.Equal("edited", File.ReadAllText(Path.Combine(root, Neighbor)));
        if (tracked) Assert.Equal("base", File.ReadAllText(Path.Combine(root, Selected)));
        else Assert.False(File.Exists(Path.Combine(root, Selected)));
    }

    [Fact]
    public async Task TargetedStatusDoesNotIncludePatternMatches()
    {
        using var folder = TemporaryDirectory.Create("lovelygit-status-literal-");
        InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(folder.Path));
        WritePair(folder.Path, "edited");
        var changes = await new WorkingTreeStatusListService(_git).GetChangesForPathAsync(
            folder.Path, Selected, CancellationToken.None);

        Assert.Equal(Selected, Assert.Single(changes.Untracked).Path);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task IndexSelectionLeavesTheNeighborAlone(bool stage)
    {
        using var folder = TemporaryDirectory.Create("lovelygit-index-literal-");
        var root = folder.Path;
        InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(root));
        WritePair(root, "edited");
        var service = new WorkingTreeIndexService(_git);
        if (stage)
        {
            await service.StageAsync(root, [Selected, Selected], false, CancellationToken.None);
        }
        else
        {
            await service.StageAsync(root, [], true, CancellationToken.None);
            await service.UnstageAsync(root, [Selected], false, CancellationToken.None);
        }

        Assert.Equal(stage ? Selected : Neighbor, Assert.Single(await ReadIndexAsync(root)).Path);
        Assert.Equal("edited", File.ReadAllText(Path.Combine(root, Selected)));
        Assert.Equal("edited", File.ReadAllText(Path.Combine(root, Neighbor)));
    }

    [Theory]
    [InlineData("changed")]
    [InlineData("gone.txt")]
    [InlineData(".git/config")]
    [InlineData("../invalid")]
    [InlineData(".")]
    [InlineData("bucket/")]
    [InlineData("bucket/.")]
    [InlineData("bucket//note")]
    [InlineData("bucket\0note")]
    [InlineData("")]
    public async Task StaleOrInvalidSecondSelectionFailsBeforeTheFirstRestore(string path)
    {
        using var folder = TemporaryDirectory.Create("lovelygit-discard-invalid-");
        var root = folder.Path;
        var head = Tracked.CopyInto(new DirectoryInfo(root));
        var tracked = Path.Combine(root, Neighbor);
        File.WriteAllText(tracked, "keep edits");
        foreach (var directory in new[] { "changed", "bucket" })
        {
            Directory.CreateDirectory(Path.Combine(root, directory));
            File.WriteAllText(Path.Combine(root, directory, "note"), "keep child");
        }
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new WorkingTreeIndexService(_git).DiscardChangesAsync(TestCheckout.At(root),
                [
                    FileChange(Neighbor, WorkingTreeChangeGroup.Unstaged),
                    FileChange(path, WorkingTreeChangeGroup.Untracked),
                ], CancellationToken.None));

        Assert.Contains("file", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("keep edits", File.ReadAllText(tracked));
        Assert.Equal("keep child", File.ReadAllText(Path.Combine(root, "changed", "note")));
        Assert.Equal("keep child", File.ReadAllText(Path.Combine(root, "bucket", "note")));
        Assert.Equal(head, File.ReadAllText(Path.Combine(root, ".git", "refs", "heads", "main")));
    }

    [Theory]
    [InlineData("Unchanged", false)]
    [InlineData("Deleted", false)]
    [InlineData("Deleted", true)]
    public async Task RejectedPartialStagePreservesTheEntireIndex(string kind, bool alreadyStaged)
    {
        using var folder = TemporaryDirectory.Create("lovelygit-partial-failure-");
        var root = folder.Path;
        InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(root));
        WritePair(root, "edited");
        await _git.ExecuteBufferedAsync(["--literal-pathspecs", "add", "--", alreadyStaged ? Selected : Neighbor], root);
        var before = await ReadIndexAsync(root);
        var service = new WorkingTreeIndexService(_git);

        var failure = await Record.ExceptionAsync(() => service.StageLineAsync(
            root, Selected, "Untracked", kind, 1, null, "missing", "", null, null, CancellationToken.None));

        Assert.NotNull(failure);
        if (kind == "Unchanged") Assert.Contains("Only changed lines", failure.Message);
        else if (alreadyStaged) Assert.Contains("no longer untracked", failure.Message);
        else Assert.Contains("apply", failure.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(before, await ReadIndexAsync(root));
        Assert.Equal("edited", File.ReadAllText(Path.Combine(root, Selected)));
        Assert.Equal("edited", File.ReadAllText(Path.Combine(root, Neighbor)));
    }

    [Fact]
    public async Task UntrackedHunkStagesOnlyTheRequestedLineAndFile()
    {
        using var folder = TemporaryDirectory.Create("lovelygit-partial-success-");
        var root = folder.Path;
        InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(root));
        WritePair(root, "first\nsecond\n");
        var service = new WorkingTreeIndexService(_git);
        var line = new WorkingTreePatchLine { ChangeType = "Inserted", NewLineNumber = 2, NewText = "second" };

        await service.StageHunkAsync(root, Selected, "Untracked", [line], CancellationToken.None);

        var entry = Assert.Single(await ReadIndexAsync(root));
        Assert.Equal(Selected, entry.Path);
        Assert.False(entry.IntentToAdd);
        Assert.Equal("second\n", await GitTestProcess.RunAsync(root, "show", ":" + Selected));
        Assert.Equal("first\nsecond\n", File.ReadAllText(Path.Combine(root, Selected)));
        Assert.Equal("first\nsecond\n", File.ReadAllText(Path.Combine(root, Neighbor)));
    }

    [Theory]
    [InlineData("tab\tname")]
    [InlineData("break\nname")]
    public async Task InvalidPatchNameCannotCreateAnIndexEntry(string name)
    {
        using var folder = TemporaryDirectory.Create("lovelygit-patch-name-");
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new WorkingTreeIndexService(_git).StageLineAsync(
                folder.Path, name, "Untracked", "Inserted", null, 1, "", "new", null, null, CancellationToken.None));
        Assert.Contains("partial patch", error.Message);
        Assert.Empty(Directory.EnumerateFileSystemEntries(folder.Path));
    }

    [Fact]
    public async Task CancelledMixedDiscardLeavesBothFilesAndTheIndexIntact()
    {
        using var folder = TemporaryDirectory.Create("lovelygit-discard-cancel-");
        var root = folder.Path;
        Tracked.CopyInto(new DirectoryInfo(root));
        var before = await ReadIndexAsync(root);
        WritePair(root, "edited");
        var extra = Path.Combine(root, "extra.txt");
        File.WriteAllText(extra, "keep");
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new WorkingTreeIndexService(_git).DiscardChangesAsync(TestCheckout.At(root),
                [
                    FileChange(Selected, WorkingTreeChangeGroup.Unstaged),
                    FileChange("extra.txt", WorkingTreeChangeGroup.Untracked),
                ], cancellation.Token));

        Assert.Equal(before, await ReadIndexAsync(root));
        Assert.Equal("edited", File.ReadAllText(Path.Combine(root, Selected)));
        Assert.Equal("keep", File.ReadAllText(extra));
    }

    private static void WritePair(string root, string text)
    {
        File.WriteAllText(Path.Combine(root, Selected), text);
        File.WriteAllText(Path.Combine(root, Neighbor), text);
    }

    private static WorkingTreeChangedFile FileChange(string path, WorkingTreeChangeGroup group) =>
        new() { Path = path, Group = group };

    private static Task<IReadOnlyList<GitIndexEntry>> ReadIndexAsync(string root) =>
        new GitIndexReader().ReadAsync(Path.Combine(root, ".git"), GitObjectFormat.Sha1, CancellationToken.None);
}
