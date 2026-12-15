using System.Text;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Worktrees;
using LovelyGit.Tests.Git.WorkingTree;

namespace LovelyGit.Tests.Git.LovelyFastGitParser;

public sealed class GitWorktreeReaderTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AbsoluteBacklinksPreserveUnicodeAndNormalizeGitSeparators(bool longPath)
    {
        using var root = TemporaryDirectory.Create("lovelygit-unicode-worktrees-");
        var git = Path.Combine(root.Path, ".git");
        var admin = Directory.CreateDirectory(Path.Combine(git, "worktrees", "review"));
        var linked = Path.Combine(root.Path, "démo 東京 🔧");
        var padding = longPath ? new string(' ', 5_000) : string.Empty;
        var pointer = Path.Combine(linked, ".git").Replace('\\', '/');
        File.WriteAllText(Path.Combine(admin.FullName, "gitdir"), padding + pointer + "\r\n", Encoding.UTF8);
        var worktrees = await GitWorktreeReader.ReadAsync(git, root.Path, CancellationToken.None);

        Assert.Equal(linked, Assert.Single(worktrees, row => !row.IsCurrent).Path);
    }

    [Fact]
    public async Task RelativeBacklinkUsesTheAdministrativeFolderAndPreservesDetachedHead()
    {
        using var root = TemporaryDirectory.Create("lovelygit-relative-worktrees-");
        var main = Path.Combine(root.Path, "main");
        var git = Path.Combine(main, ".git");
        var admin = Directory.CreateDirectory(Path.Combine(git, "worktrees", "review")).FullName;
        var linked = Directory.CreateDirectory(Path.Combine(root.Path, "linked checkout")).FullName;
        var head = new string('a', 64);
        File.WriteAllText(Path.Combine(admin, "HEAD"), head);
        File.WriteAllText(Path.Combine(admin, "gitdir"), Path.GetRelativePath(admin, Path.Combine(linked, ".git")));
        File.WriteAllText(Path.Combine(admin, "commondir"), Path.GetRelativePath(admin, git));
        File.WriteAllText(Path.Combine(linked, ".git"), $"gitdir: {Path.GetRelativePath(linked, admin)}");

        var worktrees = await GitWorktreeReader.ReadAsync(git, main, CancellationToken.None);

        var checkout = Assert.Single(worktrees, item => !item.IsCurrent);
        Assert.Equal(linked, checkout.Path);
        Assert.Null(checkout.BranchName);
        Assert.Equal(head, checkout.Head);
        Assert.Equal(admin, checkout.AdminDirectory);
    }

    [Fact]
    public async Task ReadAsync_ReturnsMainAndLinkedWorktrees()
    {
        using var root = TemporaryDirectory.Create("lovelygit-worktrees-");
        var repositoryPath = Path.Combine(root.Path, "repo");
        var linkedPath = Path.Combine(root.Path, "repo-linked");
        Directory.CreateDirectory(repositoryPath);
        await GitTestProcess.RunAsync(repositoryPath, "init");
        await GitTestProcess.RunAsync(repositoryPath, "config", "user.email", "test@example.com");
        await GitTestProcess.RunAsync(repositoryPath, "config", "user.name", "Test User");
        await File.WriteAllTextAsync(Path.Combine(repositoryPath, "file.txt"), "main");
        await GitTestProcess.RunAsync(repositoryPath, "add", ".");
        await GitTestProcess.RunAsync(repositoryPath, "commit", "-m", "initial");
        var mainBranch = (await GitTestProcess.RunAsync(repositoryPath, "branch", "--show-current")).Trim();
        await GitTestProcess.RunAsync(repositoryPath, "branch", "feature/worktree");
        await GitTestProcess.RunAsync(
            repositoryPath,
            "worktree",
            "add",
            linkedPath,
            "feature/worktree");
        var paths = await GitRepositoryDiscovery.ResolveRepositoryPathsAsync(
            repositoryPath,
            CancellationToken.None);

        var worktrees = await GitWorktreeReader.ReadAsync(
            paths.GitDirectory,
            paths.WorkTreeDirectory,
            CancellationToken.None);

        Assert.Collection(
            worktrees,
            worktree =>
            {
                Assert.True(worktree.IsCurrent);
                Assert.Equal(repositoryPath, worktree.Path);
                Assert.Equal(mainBranch, worktree.BranchName);
            },
            worktree =>
            {
                Assert.False(worktree.IsCurrent);
                Assert.Equal(linkedPath, worktree.Path);
                Assert.Equal("feature/worktree", worktree.BranchName);
            });

        var fromLinked = await GitWorktreeReader.ReadAsync(
            (await GitRepositoryDiscovery.ResolveRepositoryPathsAsync(
                linkedPath, CancellationToken.None)).WorktreeGitDirectory,
            linkedPath, CancellationToken.None);
        Assert.Equal(2, fromLinked.Count);
        Assert.True(fromLinked[0].IsCurrent);
        Assert.Equal(linkedPath, fromLinked[0].Path);
        Assert.False(fromLinked[0].IsMain);
        Assert.True(fromLinked[1].IsMain);
        Assert.Equal(repositoryPath, fromLinked[1].Path);
        Assert.Equal(mainBranch, fromLinked[1].BranchName);

        var admin = Assert.Single(Directory.GetDirectories(Path.Combine(paths.GitDirectory, "worktrees")));
        var longReason = "Portable " + new string('é', 5_000);
        var lockPath = Path.Combine(admin, "locked");
        await File.WriteAllTextAsync(
            lockPath,
            $"  {longReason}\r\n",
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        Directory.CreateDirectory(Path.Combine(paths.GitDirectory, "worktrees", "malformed"));

        worktrees = await GitWorktreeReader.ReadAsync(
            paths.GitDirectory,
            paths.WorkTreeDirectory,
            CancellationToken.None);

        var linked = Assert.Single(worktrees, item => !item.IsCurrent);
        Assert.True(linked.IsLocked);
        Assert.Equal(longReason, linked.LockReason);
        await File.WriteAllTextAsync(lockPath, string.Empty);
        worktrees = await GitWorktreeReader.ReadAsync(
            paths.GitDirectory,
            paths.WorkTreeDirectory,
            CancellationToken.None);
        linked = Assert.Single(worktrees, item => !item.IsCurrent);
        Assert.True(linked.IsLocked);
        Assert.Empty(linked.LockReason);
        var before = await File.ReadAllBytesAsync(lockPath);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => GitWorktreeReader.ReadAsync(
            paths.GitDirectory, paths.WorkTreeDirectory, cancellation.Token));
        Assert.Equal(before, await File.ReadAllBytesAsync(lockPath));
    }
}
