using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.CommitGraph;
using ExpressThat.LovelyGit.Services.Git.Worktrees;

namespace LovelyGit.Tests.Git.Worktrees;

public sealed class PrimaryCheckoutTests
{
    private readonly GitWorktreeCommandService _commands = new(new GitOperationService(new GitCliService()));

    [Fact]
    public async Task LinkedCheckoutCanOpenPrimaryWithoutChangingCurrentBranch()
    {
        using var pair = new Pair();
        var summary = await RepositoryRefsService.ReadAsync(pair.Linked, CancellationToken.None);

        Assert.Equal("feature", summary.CurrentBranchName);
        Assert.Equal(2, summary.Worktrees.Count);
        Assert.True(summary.Worktrees[0].IsCurrent);
        Assert.False(summary.Worktrees[0].IsMain);
        var primary = Assert.Single(summary.Worktrees, row => row.Path == pair.Main);
        Assert.True(primary.IsMain);
        Assert.False(primary.IsCurrent);
        Assert.Equal("main", primary.BranchName);
        Assert.Equal(pair.Main, await _commands.ValidateExistingAsync(
            await TestCheckout.At(pair.Linked)(default), pair.Main, allowCurrent: true, CancellationToken.None));
        Assert.Equal(2, (await RepositoryRefsService.ReadAsync(pair.Main, CancellationToken.None)).Worktrees.Count);
    }

    [Theory]
    [InlineData("config", "bare = true")]
    [InlineData("config", "bare")]
    [InlineData("config.worktree", "bare = yes # no checkout")]
    [InlineData("config", "worktree = ../somewhere-else")]
    public async Task NeverInfersAParentWhenMetadataDoesNotDescribeAnOrdinaryCheckout(
        string config, string setting)
    {
        using var pair = new Pair();
        File.AppendAllText(Path.Combine(pair.Git, config), $"\n[core]\n\t{setting}\n");
        var summary = await RepositoryRefsService.ReadAsync(pair.Linked, CancellationToken.None);
        var current = Assert.Single(summary.Worktrees);
        Assert.Equal(pair.Linked, current.Path);
        Assert.True(current.IsCurrent);
        Assert.False(current.IsMain);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    public async Task StaleBacklinkCannotExposeTheCurrentCheckoutAsItsOwnSibling(int siblingCount)
    {
        using var pair = new Pair();
        var stale = Path.Combine(pair.Main, "old-feature");
        File.WriteAllText(Path.Combine(pair.Admin, "gitdir"), Path.Combine(stale, ".git"));
        for (var index = 0; index < siblingCount; index++)
        {
            var sibling = Directory.CreateDirectory(Path.Combine(pair.Git, "worktrees", $"copy-{index}"));
            File.WriteAllText(Path.Combine(sibling.FullName, "gitdir"), Path.Combine(pair.Main, $"copy-{index}", ".git"));
            File.WriteAllText(Path.Combine(sibling.FullName, "HEAD"), $"ref: refs/heads/copy-{index}");
        }

        var summary = await RepositoryRefsService.ReadAsync(pair.Linked, CancellationToken.None);
        Assert.Equal(2 + siblingCount, summary.Worktrees.Count);
        Assert.Equal(pair.Linked, summary.Worktrees[0].Path);
        Assert.True(summary.Worktrees[1].IsMain);
        Assert.DoesNotContain(summary.Worktrees, row => row.Path == stale);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await _commands.ValidateExistingAsync(await TestCheckout.At(pair.Linked)(default), stale, allowCurrent: false, CancellationToken.None));
        Assert.Contains("no longer exists", error.Message);
        Assert.False(File.Exists(Path.Combine(pair.Admin, "locked")));
    }

    [Fact]
    public async Task RemovedPrimaryMetadataDoesNotInventANewCheckout()
    {
        using var pair = new Pair();
        File.Delete(Path.Combine(pair.Git, "HEAD"));
        var summary = await RepositoryRefsService.ReadAsync(pair.Linked, CancellationToken.None);
        Assert.Equal(pair.Linked, Assert.Single(summary.Worktrees).Path);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await _commands.ValidateExistingAsync(await TestCheckout.At(pair.Linked)(default), pair.Main, allowCurrent: true, CancellationToken.None));
        Assert.Contains("no longer exists", error.Message);
    }

    [Fact]
    public async Task MainCanBeDetachedAndMustAppearOnlyOnceEvenWithADuplicateBacklink()
    {
        using var pair = new Pair();
        var hash = File.ReadAllText(Path.Combine(pair.Git, "refs", "heads", "main")).Trim();
        File.WriteAllText(Path.Combine(pair.Git, "HEAD"), hash);
        var stale = Directory.CreateDirectory(Path.Combine(pair.Git, "worktrees", "stale"));
        File.WriteAllText(Path.Combine(stale.FullName, "gitdir"), pair.Git);
        var summary = await RepositoryRefsService.ReadAsync(pair.Linked, CancellationToken.None);
        Assert.Equal(2, summary.Worktrees.Count);
        var primary = Assert.Single(summary.Worktrees, row => row.IsMain);
        Assert.Null(primary.BranchName);
        Assert.Equal(hash, primary.DetachedHead);
        Assert.Equal(pair.Main, primary.Path);
    }

    [Theory]
    [InlineData("Lock")]
    [InlineData("Unlock")]
    [InlineData("Remove")]
    public async Task PrimaryRejectsLinkedMutationsBeforeCallingGit(string action)
    {
        using var pair = new Pair();
        var head = File.ReadAllText(Path.Combine(pair.Git, "HEAD"));
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => action switch
        {
            "Lock" => _commands.LockAsync(TestCheckout.At(pair.Linked), pair.Main, null, CancellationToken.None),
            "Unlock" => _commands.UnlockAsync(TestCheckout.At(pair.Linked), pair.Main, CancellationToken.None),
            _ => _commands.RemoveAsync(TestCheckout.At(pair.Linked), pair.Main, head.Trim(), true, CancellationToken.None),
        });

        Assert.Contains("main worktree", error.Message);
        Assert.Equal(head, File.ReadAllText(Path.Combine(pair.Git, "HEAD")));
        Assert.False(File.Exists(Path.Combine(pair.Git, "locked")));
        Assert.True(File.Exists(Path.Combine(pair.Linked, ".git")));
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("independent")]
    [InlineData("other-admin")]
    [InlineData("wrong-common")]
    public async Task AccessRejectsAStaleLinkEvenWhenAnotherRepositoryIsPresent(string scenario)
    {
        using var pair = new Pair();
        var pointer = Path.Combine(pair.Linked, ".git");
        File.Delete(pointer);
        if (scenario == "independent")
            InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(pair.Linked));
        if (scenario == "other-admin")
            File.WriteAllText(pointer, $"gitdir: {pair.Git}");
        if (scenario == "wrong-common")
        {
            File.WriteAllText(pointer, $"gitdir: {pair.Admin}");
            File.WriteAllText(Path.Combine(pair.Admin, "commondir"), pair.Main);
        }
        var marker = Path.Combine(pair.Linked, "keep.txt");
        File.WriteAllText(marker, "unrelated");
        var error = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await _commands.ValidateExistingAsync(await TestCheckout.At(pair.Main)(default), pair.Linked, true, CancellationToken.None));

        Assert.Contains("worktree", error.Message);
        Assert.Equal("unrelated", File.ReadAllText(marker));
        Assert.False(File.Exists(Path.Combine(pair.Admin, "locked")));
    }

    private sealed class Pair : IDisposable
    {
        private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("lovelygit-primary-");
        public string Main { get; }
        public string Git => Path.Combine(Main, ".git");
        public string Linked { get; }
        public string Admin => Path.Combine(Git, "worktrees", "feature");

        public Pair()
        {
            var main = _root.CreateSubdirectory("Primary");
            InitializedRepositoryTemplate.CopyInto(main);
            Main = main.FullName;
            Linked = _root.CreateSubdirectory("Feature").FullName;
            Directory.CreateDirectory(Admin);
            File.WriteAllText(Path.Combine(Admin, "HEAD"), "ref: refs/heads/feature\n");
            File.WriteAllText(Path.Combine(Admin, "commondir"), "../..\n");
            File.WriteAllText(Path.Combine(Admin, "gitdir"), Path.GetRelativePath(Admin, Path.Combine(Linked, ".git")));
            File.WriteAllText(Path.Combine(Linked, ".git"), $"gitdir: {Path.GetRelativePath(Linked, Admin)}");
        }

        public void Dispose() => RepositoryTemplateLifetime.DeleteDirectory(_root);
    }
}
