using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using LovelyGit.Tests.Git.RepositoryOperations;

namespace LovelyGit.Tests.Git.WorkingTree;

public sealed class IndexHandoffTests
{
    [Theory]
    [InlineData("directory", false)]
    [InlineData("staged", true)]
    [InlineData("head", true)]
    [InlineData("cancel", false)]
    [InlineData("swap", true)]
    public async Task InterruptingSelectionNeverOverwritesTheNewState(string change, bool reverse)
    {
        using var repo = TestRepository.Create();
        using var cancellation = new CancellationTokenSource();
        const string name = "shared.txt";
        var git = Path.Combine(repo.Path, ".git");
        var indexPath = Path.Combine(git, "index");
        var target = Path.Combine(repo.Path, name);
        var paths = new GitRepositoryPaths(git, git, repo.Path);
        File.WriteAllText(target, "edited");
        if (reverse && change != "staged") await repo.RunGitAsync("add", "--", name);
        var before = File.ReadAllBytes(indexPath);
        var calls = 0;
        async ValueTask<GitRepositoryPaths> Resolve(CancellationToken token)
        {
            if (++calls != 2) return paths;
            switch (change)
            {
                case "directory":
                    File.Delete(target);
                    Directory.CreateDirectory(target);
                    File.WriteAllText(Path.Combine(target, "private"), "keep");
                    break;
                case "staged":
                    var stamp = File.GetLastWriteTimeUtc(indexPath);
                    await repo.RunGitAsync("add", "--", name);
                    File.SetLastWriteTimeUtc(indexPath, stamp);
                    before = File.ReadAllBytes(indexPath);
                    break;
                case "head":
                    File.WriteAllText(Path.Combine(git, "HEAD"), "ref: refs/heads/new-branch\n");
                    break;
                case "cancel":
                    cancellation.Cancel();
                    token.ThrowIfCancellationRequested();
                    break;
                case "swap":
                    return paths with { WorktreeGitDirectory = repo.Path };
            }
            return paths;
        }

        var service = new WorkingTreeIndexService(repo.Git);
        var failure = await Record.ExceptionAsync(() =>
            service.UpdateFilesAsync(Resolve, [name], false, reverse, cancellation.Token));

        if (change == "cancel")
            Assert.IsAssignableFrom<OperationCanceledException>(failure);
        else
            Assert.Contains("Refresh", Assert.IsType<InvalidOperationException>(failure).Message);
        Assert.Equal(before, File.ReadAllBytes(indexPath));
        if (change == "directory") Assert.Equal("keep", File.ReadAllText(Path.Combine(target, "private")));
        else Assert.Equal("edited", File.ReadAllText(target));
        if (change == "head") Assert.Equal("ref: refs/heads/new-branch\n", File.ReadAllText(Path.Combine(git, "HEAD")));
    }

    [Theory]
    [InlineData("stage-all")]
    [InlineData("unstage-all")]
    [InlineData("hunk")]
    public async Task ReportCompletedMutationIfCheckoutChangesAfterGit(string operation)
    {
        using var repo = TestRepository.Create();
        var git = Path.Combine(repo.Path, ".git");
        File.WriteAllText(Path.Combine(repo.Path, "draft"), "first\nsecond\n");
        var service = new WorkingTreeIndexService(repo.Git);
        if (operation == "unstage-all") await service.StageAsync(repo.Path, [], true, default);
        var paths = new GitRepositoryPaths(git, git, repo.Path);
        var count = 0;
        ValueTask<GitRepositoryPaths> Resolve(CancellationToken token) =>
            ValueTask.FromResult(++count == (operation == "hunk" ? 3 : 2)
                ? paths with { WorkTreeDirectory = git }
                : paths);

        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() => operation == "hunk"
            ? service.ApplyHunkAsync(Resolve, "draft", "Untracked",
                [new() { ChangeType = "Inserted", NewLineNumber = 1, NewText = "first" }], false, default)
            : service.UpdateFilesAsync(Resolve, [], true, operation == "unstage-all", default));
        Assert.Contains("Git may have changed", failure.Message);
        var entries = await new GitIndexReader().ReadEntriesForPathAsync(git, GitObjectFormat.Sha1, "draft", default);
        if (operation == "unstage-all") Assert.Empty(entries);
        else Assert.Equal(0, Assert.Single(entries).Stage);
        Assert.Equal("first\nsecond\n", File.ReadAllText(Path.Combine(repo.Path, "draft")));
    }
}
