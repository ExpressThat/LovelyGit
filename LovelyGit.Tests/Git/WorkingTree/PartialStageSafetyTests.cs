using System.Text;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using ExpressThat.LovelyGit.Services.Git.WorkingTree.Models;

namespace LovelyGit.Tests.Git.WorkingTree;

public sealed class PartialStageSafetyTests
{
    [Theory]
    [InlineData("missing number")]
    [InlineData("negative number")]
    [InlineData("duplicate")]
    [InlineData("wrong side")]
    [InlineData("missing change")]
    public async Task InvalidSelectionFailsBeforeReadingARepository(string condition)
    {
        var selection = Line(1, "line");
        if (condition == "missing number") selection.NewLineNumber = null;
        if (condition == "negative number") selection.NewLineNumber = -1;
        var group = condition == "wrong side" ? "Staged" : "Unstaged";
        WorkingTreePatchLine[] lines = condition switch
        {
            "duplicate" => [selection, selection],
            "missing change" => [],
            _ => [selection],
        };

        var service = new WorkingTreeIndexService(new GitCliService());
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ApplyHunkAsync(_ => throw new Xunit.Sdk.XunitException("Unexpected repository lookup"),
                "file.txt", group, lines, false, default));
        Assert.Contains(condition switch
        {
            "missing change" => "at least one",
            "wrong side" => "unstaged",
            _ => "positive line number",
        }, error.Message);
    }

    [Theory]
    [InlineData("other checkout")]
    [InlineData("cancel")]
    [InlineData("index locked")]
    [InlineData("binary")]
    [InlineData("invalid utf8")]
    public async Task AFailedApplyLeavesNoIntentAndTheFileCanBeRetried(string reason)
    {
        using var root = TemporaryDirectory.Create("lovelygit-stage-guard-");
        InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(root.Path));
        var git = Path.Combine(root.Path, ".git");
        var file = Path.Combine(root.Path, "draft.txt");
        var content = reason switch
        {
            "binary" => new byte[] { 0, 1 },
            "invalid utf8" => new byte[] { 255, 255, 255 },
            _ => Encoding.UTF8.GetBytes("reviewed\n"),
        };
        File.WriteAllBytes(file, content);
        var index = Path.Combine(git, "index");
        var before = File.Exists(index) ? File.ReadAllBytes(index) : null;
        if (reason == "index locked") File.WriteAllText(index + ".lock", "busy");
        var paths = new GitRepositoryPaths(git, git, root.Path);
        var service = new WorkingTreeIndexService(new GitCliService());
        using var cancellation = new CancellationTokenSource();
        var lookups = 0;
        ValueTask<GitRepositoryPaths> Resolve(CancellationToken token)
        {
            if (++lookups == 2)
            {
                if (reason == "other checkout") return ValueTask.FromResult(paths with { GitDirectory = root.Path });
                if (reason == "cancel")
                {
                    cancellation.Cancel();
                    token.ThrowIfCancellationRequested();
                }
            }
            return ValueTask.FromResult(paths);
        }

        var failure = await Record.ExceptionAsync(() => service.ApplyHunkAsync(
            Resolve, "draft.txt", "Untracked", [Line(1, "reviewed")], false, cancellation.Token));
        if (reason == "cancel")
            Assert.IsAssignableFrom<OperationCanceledException>(failure);
        else
            Assert.Contains(reason switch
            {
                "binary" => "Binary files",
                "invalid utf8" => "UTF-8",
                "index locked" => "index.lock",
                _ => "Refresh",
            }, Assert.IsType<InvalidOperationException>(failure).Message);
        Assert.Equal(before, File.Exists(index) ? File.ReadAllBytes(index) : null);
        Assert.Equal(content, File.ReadAllBytes(file));
        if (reason == "index locked")
        {
            Assert.Equal("busy", File.ReadAllText(index + ".lock"));
            File.Delete(index + ".lock");
        }
        File.WriteAllText(file, "reviewed\n");
        await service.StageHunkAsync(root.Path, "draft.txt", "Untracked", [Line(1, "reviewed")], default);
        var entries = await new GitIndexReader().ReadEntriesForPathAsync(git, GitObjectFormat.Sha1, "draft.txt", default);
        Assert.False(Assert.Single(entries).IntentToAdd);
        Assert.Equal("reviewed\n", File.ReadAllText(file));
    }

    [Fact]
    public void EditedTextAndEndingCannotInjectExtraLines()
    {
        var selected = Line(1, "reviewed\nextra");
        Assert.Throws<InvalidOperationException>(() =>
            new PartialStageSelection([selected]).Apply("", "reviewed\n", false, default));
        var ending = Line(1, "reviewed") with { NewLineEnding = "\nextra\n" };
        Assert.Throws<InvalidOperationException>(() =>
            new PartialStageSelection([ending]).Apply("", "reviewed\n", false, default));
    }

    [Fact]
    public void CannotJoinAnUnterminatedLineToAnUnrelatedInsertion()
    {
        var selected = Line(2, "after");
        var failure = Assert.Throws<InvalidOperationException>(() =>
            new PartialStageSelection([selected]).Apply("before", "before\nafter\n", false, default));
        Assert.Contains("final newline", failure.Message);
    }

    [Fact]
    public void PreservesWhitespaceOutsideTheSelectionIncludingMixedEndings()
    {
        var selected = new WorkingTreePatchLine
        {
            OldLineNumber = 2,
            NewLineNumber = 3,
            OldText = "before",
            NewText = "after",
            OldLineEnding = "\r",
            NewLineEnding = "\r\n",
            ChangeType = "Modified",
        };
        var result = new PartialStageSelection([selected]).Apply(
            " first\r\nbefore\rlast", "extra\nfirst\nafter\r\nlast", false, default);
        Assert.Equal(" first\r\nafter\r\nlast", result);
    }

    private static WorkingTreePatchLine Line(int number, string text) => new()
    {
        ChangeType = "Inserted",
        NewLineNumber = number,
        NewText = text,
    };
}
