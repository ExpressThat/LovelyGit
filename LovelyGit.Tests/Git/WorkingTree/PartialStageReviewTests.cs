using System.Text;
using CliWrap;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using ExpressThat.LovelyGit.Services.Git.WorkingTree.Models;

namespace LovelyGit.Tests.Git.WorkingTree;

public sealed class PartialStageReviewTests
{
    private const string PathName = "lines.txt";
    private const string Before = "alpha\nbeta\ngamma\ndelta\nepsilon\n";
    private const string Both = "first\nalpha\nbeta\nsecond\ngamma\ndelta\nepsilon\n";
    private static readonly RepositoryTemplate<string> Baseline = new("lovelygit-line-review-", Seed);
    private readonly WorkingTreeIndexService _service = new(new GitCliService());

    [Fact]
    public async Task SelectingOnlyLaterInsertionUsesIndexCoordinatesInBothDirections()
    {
        using var root = Create(Both);
        await Stage(root, Insert(4, "second"));
        await AssertIndex(root, "alpha\nbeta\nsecond\ngamma\ndelta\nepsilon\n");

        await Stage(root, Insert(1, "first"));
        await AssertIndex(root, Both);
        await _service.UnstageHunkAsync(root.Path, PathName, [Insert(4, "second")], default);
        await AssertIndex(root, "first\n" + Before);
        Assert.Equal(Both, File.ReadAllText(Path.Combine(root.Path, PathName)));
    }

    [Fact]
    public async Task RestoringALaterDeletionDoesNotAlsoRestoreAnEarlierDeletion()
    {
        using var root = Create("beta\ngamma\nepsilon\n");
        await Stage(root, Delete(1, "alpha"), Delete(4, "delta"));
        await AssertIndex(root, "beta\ngamma\nepsilon\n");
        await _service.UnstageHunkAsync(root.Path, PathName, [Delete(4, "delta")], default);
        await AssertIndex(root, "beta\ngamma\ndelta\nepsilon\n");
    }

    [Theory]
    [InlineData("worktree")]
    [InlineData("deleted")]
    [InlineData("line-ending")]
    [InlineData("middle of hunk")]
    [InlineData("untracked")]
    [InlineData("restored")]
    public async Task StaleSelectionCannotChangeAnyIndexEntry(string condition)
    {
        using var root = Create(Both);
        var file = Path.Combine(root.Path, PathName);
        WorkingTreePatchLine[] selection = [Insert(4, "second")];
        switch (condition)
        {
            case "worktree": File.WriteAllText(file, Both.Replace("second", "edited")); break;
            case "deleted": File.Delete(file); break;
            case "line-ending": File.WriteAllText(file, Both.Replace("second\n", "second\r\n")); break;
            case "middle of hunk": selection = [Insert(1, "first"), Insert(4, "stale")]; break;
            case "restored": selection = [Delete(2, "beta")]; break;
            case "untracked":
                file = Path.Combine(root.Path, "other.txt");
                File.WriteAllText(file, "other\n");
                break;
        }

        var index = Path.Combine(root.Path, ".git", "index");
        var prior = File.ReadAllBytes(index);
        var text = File.Exists(file) ? File.ReadAllText(file) : null;
        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.StageHunkAsync(root.Path, Path.GetFileName(file),
                condition == "untracked" ? "Untracked" : "Unstaged", selection, default));
        Assert.Contains("refresh", failure.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(prior, File.ReadAllBytes(index));
        Assert.Equal(text, File.Exists(file) ? File.ReadAllText(file) : null);
        File.WriteAllText(Path.Combine(root.Path, PathName), Both);
        await Stage(root, Insert(1, "first"));
        await AssertIndex(root, "first\n" + Before);
    }

    [Fact]
    public async Task UnstageRejectsAStaleDeletionWhenIndexWasAlreadyRestored()
    {
        using var root = Create(Before);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.UnstageHunkAsync(root.Path, PathName, [Delete(2, "beta")], default));
        Assert.Contains("refresh", error.Message, StringComparison.OrdinalIgnoreCase);
        await AssertIndex(root, Before);
    }

    [Fact]
    public async Task CombinedDeleteAndInsertMayBeSelectedSeparately()
    {
        using var root = Create(Before.Replace("beta", "new"));
        await Stage(root, Insert(2, "new"));
        await AssertIndex(root, Before.Replace("beta", "beta\nnew"));
        await Stage(root, Delete(2, "beta"));
        await AssertIndex(root, Before.Replace("beta", "new"));
        await _service.UnstageHunkAsync(root.Path, PathName, [Delete(2, "beta")], default);
        await AssertIndex(root, Before.Replace("beta", "beta\nnew"));
    }

    [Fact]
    public async Task CompleteDeletionCanBeRestoredOneLineAtATime()
    {
        using var root = Create(Before);
        var file = Path.Combine(root.Path, PathName);
        File.Delete(file);
        await Stage(root, Delete(1, "alpha"), Delete(2, "beta"), Delete(3, "gamma"),
            Delete(4, "delta"), Delete(5, "epsilon"));
        var git = Path.Combine(root.Path, ".git");
        Assert.Empty(await new GitIndexReader().ReadEntriesForPathAsync(git, GitObjectFormat.Sha1, PathName, default));
        await _service.UnstageHunkAsync(root.Path, PathName, [Delete(3, "gamma")], default);
        await AssertIndex(root, "gamma\n");
        Assert.False(File.Exists(file));
        await _service.UnstageHunkAsync(root.Path, PathName,
            [Delete(1, "alpha"), Delete(2, "beta"), Delete(4, "delta"), Delete(5, "epsilon")], default);
        await AssertIndex(root, Before);
        Assert.False(File.Exists(file));
    }

    [Fact]
    public async Task NewFileReturnsToUntrackedWhenLastStagedLineIsRemoved()
    {
        using var root = Create(Before);
        const string name = "new file.txt";
        var file = Path.Combine(root.Path, name);
        File.WriteAllText(file, "first\nsecond\n");
        await _service.StageHunkAsync(root.Path, name, "Untracked", [Insert(2, "second")], default);
        await _service.UnstageHunkAsync(root.Path, name, [Insert(1, "second")], default);
        Assert.Empty(await new GitIndexReader().ReadEntriesForPathAsync(
            Path.Combine(root.Path, ".git"), GitObjectFormat.Sha1, name, default));
        Assert.Equal("first\nsecond\n", File.ReadAllText(file));
    }

    [Fact]
    public async Task NewlyIgnoredFileCannotBePartiallyStaged()
    {
        using var root = Create(Before);
        const string name = "ignored.txt";
        var file = Path.Combine(root.Path, name);
        File.WriteAllText(file, "do not stage\n");
        File.WriteAllText(Path.Combine(root.Path, ".gitignore"), name + "\n");
        var index = Path.Combine(root.Path, ".git", "index");
        var before = File.ReadAllBytes(index);
        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.StageHunkAsync(root.Path, name, "Untracked", [Insert(1, "do not stage")], default));
        Assert.Contains("ignored", failure.Message);
        Assert.Equal(before, File.ReadAllBytes(index));
        Assert.Equal("do not stage\n", File.ReadAllText(file));
    }

    [Fact]
    public async Task GitRejectsAnIndexedEditMadeAfterThePatchWasPrepared()
    {
        using var root = Create(Both);
        var git = new GitCliService();
        var patch = PartialStagePatch.Build(PathName, Before, Both, null, null);
        await Stage(root, Insert(1, "first"));
        var index = Path.Combine(root.Path, ".git", "index");
        var before = File.ReadAllBytes(index);
        var result = await git.CreateCommand(["apply", "--cached", "--whitespace=nowarn", "-"],
                root.Path, validateExitCode: false)
            .WithStandardInputPipe(PipeSource.FromBytes(patch))
            .ExecuteAsync();
        Assert.NotEqual(0, result.ExitCode);
        Assert.Equal(before, File.ReadAllBytes(index));
        await AssertIndex(root, "first\n" + Before);
        Assert.Equal(Both, File.ReadAllText(Path.Combine(root.Path, PathName)));
    }

    private Task Stage(TemporaryDirectory root, params WorkingTreePatchLine[] lines) =>
        _service.StageHunkAsync(root.Path, PathName, "Unstaged", lines, default);

    private static WorkingTreePatchLine Insert(int number, string text) =>
        new() { ChangeType = "Inserted", NewLineNumber = number, NewText = text, NewLineEnding = "\n" };

    private static WorkingTreePatchLine Delete(int number, string text) =>
        new() { ChangeType = "Deleted", OldLineNumber = number, OldText = text, OldLineEnding = "\n" };

    private static TemporaryDirectory Create(string changed)
    {
        var root = TemporaryDirectory.Create("lovelygit-line-selection-");
        Baseline.CopyInto(new DirectoryInfo(root.Path));
        File.WriteAllText(Path.Combine(root.Path, PathName), changed);
        return root;
    }

    private static string Seed(DirectoryInfo directory)
    {
        var root = directory.FullName;
        InitializedRepositoryTemplate.CopyInto(directory);
        File.AppendAllText(Path.Combine(root, ".git", "config"), "\n[core]\n\tautocrlf = false\n");
        File.WriteAllText(Path.Combine(root, PathName), Before);
        GitTestProcess.RunAsync(root, "add", PathName).GetAwaiter().GetResult();
        GitTestProcess.RunAsync(root, "commit", "-m", "before").GetAwaiter().GetResult();
        return root;
    }

    private static async Task AssertIndex(TemporaryDirectory root, string expected)
    {
        var git = Path.Combine(root.Path, ".git");
        var entries = await new GitIndexReader().ReadEntriesForPathAsync(git, GitObjectFormat.Sha1, PathName, default);
        using var store = new GitObjectStore(git, GitObjectFormat.Sha1);
        var blob = await store.ReadObjectAsync(Assert.Single(entries).ObjectId, default);
        Assert.Equal(expected, Encoding.UTF8.GetString(blob.Data));
    }
}
