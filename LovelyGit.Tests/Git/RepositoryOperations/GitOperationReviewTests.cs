using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Operations;
using LovelyGit.Tests.Git.WorkingTree;

namespace LovelyGit.Tests.Git.RepositoryOperations;

public sealed class GitOperationReviewTests
{
    [Theory]
    [InlineData("CHERRY_PICK_HEAD", GitRepositoryOperationKind.CherryPick)]
    [InlineData("REVERT_HEAD", GitRepositoryOperationKind.Revert)]
    [InlineData("MERGE_HEAD", GitRepositoryOperationKind.Merge)]
    [InlineData("rebase-apply/next", GitRepositoryOperationKind.Rebase)]
    [InlineData("rebase-merge/msgnum", GitRepositoryOperationKind.Rebase)]
    public async Task OnlyTheReviewedOperationInThisCheckoutCanProceed(string name, GitRepositoryOperationKind kind)
    {
        using var folder = TemporaryDirectory.Create("lovelygit-operation-review-");
        var root = folder.Path;
        InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(root));
        Assert.Null(await GitOperationReview.ReadAsync(root, CancellationToken.None));

        var marker = Path.Combine(root, ".git", name);
        Directory.CreateDirectory(Path.GetDirectoryName(marker)!);
        File.WriteAllText(marker, "1");
        var paths = await TestCheckout.At(root)(default);
        var first = await GitOperationReview.ReadAsync(root, CancellationToken.None);
        Assert.NotNull(first);
        Assert.Equal(kind, first.Value.Kind);
        await GitOperationReview.RequireCurrentAsync(paths, kind, first.Value.Id, CancellationToken.None);
        var missing = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            GitOperationReview.RequireCurrentAsync(paths, kind, null, CancellationToken.None));
        Assert.Contains("review", missing.Message);

        var stamp = File.GetLastWriteTimeUtc(marker);
        File.WriteAllText(marker, "2");
        File.SetLastWriteTimeUtc(marker, stamp);
        var stale = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            GitOperationReview.RequireCurrentAsync(paths, kind, first.Value.Id, CancellationToken.None));
        Assert.Contains("operation changed", stale.Message);
        Assert.Equal("2", File.ReadAllText(marker));
    }

    [Fact]
    public async Task HeadChangesAndDisappearingOperationsInvalidateConfirmation()
    {
        using var folder = TemporaryDirectory.Create("lovelygit-operation-head-");
        var root = folder.Path;
        InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(root));
        var marker = Path.Combine(root, ".git", "MERGE_HEAD");
        File.WriteAllText(marker, new string('1', 40));
        var paths = await TestCheckout.At(root)(default);
        var first = await GitOperationReview.ReadAsync(root, CancellationToken.None);
        Assert.NotNull(first);
        var head = Path.Combine(root, ".git", "refs", "heads", "main");
        File.WriteAllText(head, new string('2', 40));
        var changed = await GitOperationReview.ReadAsync(root, CancellationToken.None);
        Assert.NotNull(changed);
        Assert.NotEqual(first.Value.Id, changed.Value.Id);

        File.Delete(marker);
        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            GitOperationReview.RequireCurrentAsync(paths, changed.Value.Kind, changed.Value.Id, CancellationToken.None));
        Assert.Contains("changed", failure.Message);
        Assert.Equal(new string('2', 40), File.ReadAllText(head));
        Assert.False(File.Exists(marker));
    }

    [Fact]
    public async Task CancelledReviewAndUnreadableHeadDoNotTouchTheOperation()
    {
        using var folder = TemporaryDirectory.Create("lovelygit-operation-cancel-");
        var root = folder.Path;
        InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(root));
        var marker = Path.Combine(root, ".git", "MERGE_HEAD");
        File.WriteAllText(marker, "keep");
        var head = Path.Combine(root, ".git", "HEAD");
        File.WriteAllText(head, "broken");
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            GitOperationReview.ReadAsync(root, new CancellationToken(true)));
        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            GitOperationReview.ReadAsync(root, CancellationToken.None));
        Assert.Contains("HEAD", failure.Message);
        Assert.Equal("broken", File.ReadAllText(head));
        Assert.Equal("keep", File.ReadAllText(marker));
    }
}
