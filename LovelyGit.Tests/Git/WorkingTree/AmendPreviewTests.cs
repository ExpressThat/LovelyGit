using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using LovelyGit.Tests.Git.Branches;
using LovelyGit.Tests.Git.Cli;

namespace LovelyGit.Tests.Git.WorkingTree;

public sealed class AmendPreviewTests
{
    [Fact]
    public async Task CancelledAmendStopsBeforeLookingUpTheWorkingTree()
    {
        using var root = TemporaryDirectory.Create("lovelygit-cancel-amend-");
        var token = new CancellationToken(canceled: true);
        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new WorkingTreeIndexService(new GitCliService()).CommitStagedChangesAsync(
                TestCheckout.At(root.Path), "Reword", "", true, false, token, new string('a', 40)));
        Assert.Equal(token, error.CancellationToken);
        Assert.Empty(Directory.GetFileSystemEntries(root.Path));
    }

    [Fact]
    public async Task LinkedWorktreeChecksItsOwnHeadAndTheCommonObjectFormat()
    {
        using var root = TemporaryDirectory.Create("lovelygit-linked-amend-");
        var common = Directory.CreateDirectory(Path.Combine(root.Path, "common"));
        var linked = Directory.CreateDirectory(Path.Combine(root.Path, "linked"));
        var worktree = Directory.CreateDirectory(Path.Combine(root.Path, "checkout"));
        File.WriteAllText(Path.Combine(worktree.FullName, ".git"), "gitdir: ../linked\n");
        File.WriteAllText(Path.Combine(linked.FullName, "commondir"), "../common\n");
        File.WriteAllText(Path.Combine(common.FullName, "config"), "[extensions]\nobjectFormat = sha256\n");
        var preview = new string('a', 64);
        var moved = new string('b', 64);
        var currentHead = Path.Combine(linked.FullName, "HEAD");
        var commonHead = Path.Combine(common.FullName, "HEAD");
        File.WriteAllText(commonHead, preview);
        File.WriteAllText(currentHead, moved);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new WorkingTreeIndexService(new GitCliService()).CommitStagedChangesAsync(
                TestCheckout.At(worktree.FullName), "Reword", "", true, false, CancellationToken.None, preview));

        Assert.Contains("HEAD changed", error.Message);
        Assert.Equal(preview, File.ReadAllText(commonHead));
        Assert.Equal(moved, File.ReadAllText(currentHead));
        Assert.False(File.Exists(Path.Combine(linked.FullName, "index")));
    }

    [Fact]
    public async Task ChangedHeadRejectsAmendWithoutWritingAndAllowsAFreshPreview()
    {
        using var repository = TemporaryGitRepository.Create();
        var service = new WorkingTreeIndexService(repository.GitCliService);
        var preview = repository.HeadCommitHash;
        var file = Path.Combine(repository.Path, "note.txt");
        File.WriteAllText(file, "new content");
        await service.StageAsync(repository.Path, ["note.txt"], false, CancellationToken.None);
        await service.CommitStagedChangesAsync(TestCheckout.At(repository.Path), "Meanwhile", "", false, false, CancellationToken.None);
        File.WriteAllText(file, "next change");
        await service.StageAsync(repository.Path, ["note.txt"], false, CancellationToken.None);
        var git = Path.Combine(repository.Path, ".git");
        var branch = Path.Combine(git, "refs", "heads", "master");
        var index = Path.Combine(git, "index");
        var before = File.ReadAllBytes(index);
        var current = File.ReadAllText(branch).Trim();
        Assert.NotEqual(preview, current);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CommitStagedChangesAsync(TestCheckout.At(repository.Path), "Reword", "", true, false,
                CancellationToken.None, preview));

        Assert.Contains("HEAD changed", error.Message);
        Assert.Equal(current, File.ReadAllText(branch).Trim());
        Assert.Equal(before, File.ReadAllBytes(index));
        Assert.Equal("next change", File.ReadAllText(file));
        Assert.False(File.Exists(index + ".lock"));
        var message = await new HeadCommitMessageService().GetAsync(repository.Path, CancellationToken.None);
        Assert.Equal("Meanwhile", message.Title);
        await service.CommitStagedChangesAsync(TestCheckout.At(repository.Path), "Reword", "", true, false,
            CancellationToken.None, message.Hash, message.HeadReference);
        var updated = await new HeadCommitMessageService().GetAsync(repository.Path, CancellationToken.None);
        Assert.Equal("Reword", updated.Title);
        Assert.Equal(preview, updated.FirstParentHash);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abcdef")]
    [InlineData("zzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzz")]
    public async Task InvalidPreviewFailsBeforeRepositoryDiscovery(string? preview)
    {
        using var root = TemporaryDirectory.Create("lovelygit-bad-amend-");
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new WorkingTreeIndexService(new GitCliService()).CommitStagedChangesAsync(
                TestCheckout.At(root.Path), "Reword", "", true, false, CancellationToken.None, preview));
        Assert.Contains("preview", error.Message);
        Assert.Empty(Directory.GetFileSystemEntries(root.Path));
    }

    [Fact]
    public async Task UnbornHeadCannotBeAmended()
    {
        using var root = TemporaryDirectory.Create("lovelygit-unborn-amend-");
        var git = Directory.CreateDirectory(Path.Combine(root.Path, ".git"));
        var head = Path.Combine(git.FullName, "HEAD");
        File.WriteAllText(head, "ref: refs/heads/main\n");
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new WorkingTreeIndexService(new GitCliService()).CommitStagedChangesAsync(
                TestCheckout.At(root.Path), "Reword", "", true, false, CancellationToken.None, new string('a', 40)));
        Assert.Contains("HEAD changed", error.Message);
        Assert.Equal("ref: refs/heads/main\n", File.ReadAllText(head));
        Assert.Single(git.EnumerateFileSystemInfos());
    }
}
