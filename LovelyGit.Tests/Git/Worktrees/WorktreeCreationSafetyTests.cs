using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.Worktrees;
using LovelyGit.Tests.Git.WorkingTree;

namespace LovelyGit.Tests.Git.Worktrees;

public sealed class WorktreeCreationSafetyTests
{
    private readonly GitWorktreeCommandService _service = new(new GitOperationService(new GitCliService()));

    [Theory]
    [InlineData("destination", "destination changed")]
    [InlineData("parent", "destination changed")]
    [InlineData("file appeared", "must be empty")]
    [InlineData("branch deleted", "local branch")]
    [InlineData("source", "checkout changed")]
    [InlineData("cancel", "")]
    public async Task RechecksAllInputsBeforeCreatingAWorktree(string change, string expected)
    {
        using var directory = TemporaryDirectory.Create("lovelygit-add-guard-");
        var main = Directory.CreateDirectory(Path.Combine(directory.Path, "main"));
        var tip = InitializedRepositoryTemplate.CopyInto(main);
        var git = Path.Combine(main.FullName, ".git");
        var branch = Path.Combine(git, "refs", "heads", "review");
        File.WriteAllText(branch, tip + "\n");
        var parent = Directory.CreateDirectory(Path.Combine(directory.Path, "destination"));
        var target = Path.Combine(parent.FullName, "review");
        if (change != "parent") Directory.CreateDirectory(target);
        var moved = Path.Combine(directory.Path, "moved");
        var original = TestCheckout.At(main.FullName);
        using var cancellation = new CancellationTokenSource();
        var checks = 0;
        ResolveSavedCheckout resolve = async token =>
        {
            var paths = await original(token);
            if (++checks != 2) return paths;
            switch (change)
            {
                case "destination":
                    Directory.Move(target, moved);
                    Directory.CreateDirectory(target);
                    break;
                case "parent":
                    Directory.Move(parent.FullName, moved);
                    Directory.CreateDirectory(parent.FullName);
                    break;
                case "file appeared":
                    File.WriteAllText(Path.Combine(target, "private"), "keep");
                    break;
                case "branch deleted":
                    File.Delete(branch);
                    File.WriteAllText(Path.Combine(git, "refs", "tags", "review"), tip + "\n");
                    break;
                case "source":
                    return paths with { WorkTreeDirectory = directory.Path };
                case "cancel":
                    cancellation.Cancel();
                    break;
            }
            return paths;
        };

        var error = await Record.ExceptionAsync(() =>
            _service.CreateAsync(resolve, target, "review", cancellation.Token));

        Assert.Equal(2, checks);
        Assert.False(File.Exists(Path.Combine(target, ".git")));
        Assert.False(Directory.Exists(Path.Combine(git, "worktrees")));
        Assert.Equal("ref: refs/heads/main", File.ReadAllText(Path.Combine(git, "HEAD")).Trim());
        if (change == "parent") Assert.False(Directory.Exists(target));
        if (change == "file appeared") Assert.Equal("keep", File.ReadAllText(Path.Combine(target, "private")));
        if (change == "branch deleted") Assert.False(File.Exists(branch));
        if (change == "cancel") Assert.IsAssignableFrom<OperationCanceledException>(error);
        else Assert.Contains(expected, Assert.IsType<InvalidOperationException>(error).Message);
    }

    [Theory]
    [InlineData("relative", "review")]
    [InlineData("", "review")]
    [InlineData("valid", "bad..name")]
    [InlineData("valid", "-f")]
    public async Task RejectsInvalidInputBeforeSourceLookup(string path, string branch)
    {
        using var directory = TemporaryDirectory.Create("lovelygit-create-invalid-");
        var target = path == "valid" ? Path.Combine(directory.Path, "child") : path;
        await Assert.ThrowsAsync<ArgumentException>(() =>
            _service.CreateAsync(_ => throw new InvalidOperationException(), target, branch, default));
        Assert.Empty(Directory.GetFileSystemEntries(directory.Path));
    }

    [Fact]
    public async Task CheckedOutBranchFailsCleanlyAndPackedBranchCanUseSameEmptyDestination()
    {
        using var directory = TemporaryDirectory.Create("lovelygit-add-packed-");
        var root = Directory.CreateDirectory(Path.Combine(directory.Path, "main"));
        var tip = InitializedRepositoryTemplate.CopyInto(root);
        var git = Path.Combine(root.FullName, ".git");
        File.WriteAllText(Path.Combine(git, "packed-refs"), $"{tip} refs/heads/review\n");
        var target = Path.Combine(directory.Path, "new parent", "linked");
        var resolve = TestCheckout.At(root.FullName);
        var failure = await Assert.ThrowsAsync<GitOperationException>(() =>
            _service.CreateAsync(resolve, target, "main", default));

        Assert.Contains("not checked out", failure.Message);
        Assert.False(Directory.Exists(target));
        Assert.False(Directory.Exists(Path.Combine(git, "worktrees")));
        await _service.CreateAsync(resolve, target, "review", default);
        var linked = await TestCheckout.At(target)(default);
        Assert.Equal("ref: refs/heads/review", File.ReadAllText(Path.Combine(linked.WorktreeGitDirectory, "HEAD")).Trim());
        Assert.Equal("ref: refs/heads/main", File.ReadAllText(Path.Combine(git, "HEAD")).Trim());
    }

    [Fact]
    public async Task PostCheckoutChangeIsReportedWithoutRemovingTheCreatedFolder()
    {
        using var directory = TemporaryDirectory.Create("lovelygit-post-checkout-");
        var root = Directory.CreateDirectory(Path.Combine(directory.Path, "main"));
        var tip = InitializedRepositoryTemplate.CopyInto(root);
        File.WriteAllText(Path.Combine(root.FullName, ".git", "refs", "heads", "review"), tip + "\n");
        var target = Path.Combine(directory.Path, "review");
        var local = Path.Combine(target, "local");
        ResolveSavedCheckout resolve = async token =>
        {
            if (File.Exists(Path.Combine(target, ".git")))
            {
                var linked = await TestCheckout.At(target)(token);
                File.WriteAllText(Path.Combine(linked.WorktreeGitDirectory, "HEAD"), tip + "\n");
                File.WriteAllText(local, "keep");
            }
            return await TestCheckout.At(root.FullName)(token);
        };

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.CreateAsync(resolve, target, "review", default));

        Assert.Contains("Git created the worktree", error.Message);
        Assert.Equal("keep", File.ReadAllText(local));
        Assert.True(File.Exists(Path.Combine(target, ".git")));
    }
}
