using ExpressThat.LovelyGit.Services.Git.CommitGraph;
using ExpressThat.LovelyGit.Services.Git.Worktrees;

namespace LovelyGit.Tests.Git.Worktrees;

public sealed class WorktreeIsolationTests
{
    // No operation may get as far as launching Git for an invalid or ambiguous row.
    private readonly GitWorktreeCommandService _commands = new(null!);

    [Theory]
    [InlineData(1, "bad-name")]
    [InlineData(1, "nul")]
    [InlineData(4, "nul")]
    [InlineData(4, "invalid-utf8")]
    [InlineData(4, "oversized")]
    [InlineData(4, "multiline")]
    public async Task InvalidBacklinkDoesNotLoseRefsOrOtherCheckouts(int healthy, string damage)
    {
        using var fixture = new Fixture(healthy);
        var path = Path.Combine(fixture.Admin, "gitdir");
        var marker = Path.Combine(fixture.Target, ".git");
        if (damage == "invalid-utf8")
            File.WriteAllBytes(path, [.. "../"u8, 0xff, .. "/.git"u8]);
        else
            File.WriteAllText(path, damage switch
            {
                "bad-name" => Path.Combine(fixture.Target, "other"),
                "nul" => "../bad\0folder/.git",
                "multiline" => marker + "\n" + marker,
                "oversized" => new string(' ', 256 * 1024) + marker,
                _ => throw new ArgumentOutOfRangeException(nameof(damage)),
            });
        var before = File.ReadAllBytes(path);

        await fixture.AssertHealthyAsync(healthy);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await _commands.ValidateExistingAsync(await TestCheckout.At(fixture.Main)(default), fixture.Target, true, default));
        Assert.Contains("no longer exists", error.Message);
        Assert.Equal(before, File.ReadAllBytes(path));
        File.WriteAllText(path, marker);
        await fixture.AssertRepairedAsync(healthy);
    }

    [Theory]
    [InlineData(1, "gitdir")]
    [InlineData(4, "HEAD")]
    public async Task UnreadableSiblingRecoversWithoutReopeningTheCurrentCheckout(int healthy, string name)
    {
        using var fixture = new Fixture(healthy);
        var path = Path.Combine(fixture.Admin, name);
        var before = File.ReadAllText(path);
        using (File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            await fixture.AssertHealthyAsync(healthy);
            var error = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
                await _commands.ValidateExistingAsync(await TestCheckout.At(fixture.Main)(default), fixture.Target, false, default));
            Assert.Contains("worktree", error.Message);
        }

        Assert.Equal(before, File.ReadAllText(path));
        await fixture.AssertRepairedAsync(healthy);
    }

    [Theory]
    [InlineData("")]
    [InlineData("ref: refs/heads/")]
    [InlineData("ref: refs/heads/a..b")]
    [InlineData("ref: refs/heads/bad\nref: refs/heads/main")]
    [InlineData("1234")]
    [InlineData(null)]
    public async Task InvalidSiblingHeadCannotAuthorizeAStaleCommand(string? head)
    {
        using var fixture = new Fixture(1);
        var path = Path.Combine(fixture.Admin, "HEAD");
        if (head == null) File.Delete(path);
        else File.WriteAllText(path, head);

        await fixture.AssertHealthyAsync(1);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _commands.RemoveAsync(TestCheckout.At(fixture.Main), fixture.Target, Fixture.Head, true, default));
        Assert.Contains("HEAD", error.Message);
        var openError = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await _commands.ValidateExistingAsync(await TestCheckout.At(fixture.Main)(default), fixture.Target, true, default));
        Assert.Contains("HEAD", openError.Message);
        Assert.Equal(head, File.Exists(path) ? File.ReadAllText(path) : null);
        File.WriteAllText(path, Fixture.Head);
        await fixture.AssertRepairedAsync(1);
    }

    [Fact]
    public async Task UnreadablePrimaryHeadDoesNotHideTheLinkedCheckout()
    {
        using var fixture = new Fixture(1);
        var path = Path.Combine(fixture.Main, ".git", "HEAD");
        var before = File.ReadAllText(path);
        using (File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            var summary = await RepositoryRefsService.ReadAsync(fixture.Target, default);
            Assert.Equal("review", summary.CurrentBranchName);
            Assert.Equal(fixture.Target, Assert.Single(summary.Worktrees, t => t.IsCurrent).Path);
            Assert.DoesNotContain(summary.Worktrees, t => t.IsMain);
            var error = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
                await _commands.ValidateExistingAsync(await TestCheckout.At(fixture.Target)(default), fixture.Main, true, default));
            Assert.Contains("HEAD", error.Message);
        }

        var repaired = await RepositoryRefsService.ReadAsync(fixture.Target, default);
        Assert.Equal(fixture.Main, Assert.Single(repaired.Worktrees, t => t.IsMain).Path);
        Assert.Equal(before, File.ReadAllText(path));
    }

    [Fact]
    public async Task OversizedOrUnreadableLockReasonStillProtectsTheCheckout()
    {
        using var fixture = new Fixture(1);
        var path = Path.Combine(fixture.Admin, "locked");
        File.WriteAllText(path, new string('x', 256 * 1024));
        using (File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            await CheckLockAsync();
        await CheckLockAsync();
        Assert.Equal(256 * 1024, new FileInfo(path).Length);
        File.WriteAllText(path, "Offline drive");
        var repaired = await RepositoryRefsService.ReadAsync(fixture.Main, default);
        Assert.Equal("Offline drive", Assert.Single(repaired.Worktrees, t => t.Path == fixture.Target).LockReason);

        async Task CheckLockAsync()
        {
            var summary = await RepositoryRefsService.ReadAsync(fixture.Main, default);
            var linked = Assert.Single(summary.Worktrees, item => item.Path == fixture.Target);
            Assert.True(linked.IsLocked);
            Assert.Equal("Lock reason unavailable", linked.LockReason);
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                _commands.RemoveAsync(TestCheckout.At(fixture.Main), fixture.Target, Fixture.Head, true, default));
            Assert.Contains("Unlock", error.Message);
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    public async Task ConflictingBacklinksCannotChooseAnArbitraryCheckout(int healthy)
    {
        using var fixture = new Fixture(healthy);
        var other = fixture.Add("other", fixture.Target);
        var backlink = Path.Combine(other, "gitdir");
        var before = File.ReadAllText(backlink);

        await fixture.AssertHealthyAsync(healthy);
        foreach (var action in new Func<Task>[]
        {
            async () => await _commands.ValidateExistingAsync(await TestCheckout.At(fixture.Main)(default), fixture.Target, true, default),
            () => _commands.LockAsync(TestCheckout.At(fixture.Main), fixture.Target, null, default),
            () => _commands.UnlockAsync(TestCheckout.At(fixture.Main), fixture.Target, default),
            () => _commands.RemoveAsync(TestCheckout.At(fixture.Main), fixture.Target, Fixture.Head, true, default),
        })
        {
            var error = await Assert.ThrowsAsync<InvalidOperationException>(action);
            Assert.Contains("Multiple worktree", error.Message);
        }
        Assert.Equal(before, File.ReadAllText(backlink));
        Assert.False(File.Exists(Path.Combine(other, "locked")));
        Assert.False(File.Exists(Path.Combine(fixture.Admin, "locked")));
        File.Delete(backlink);
        await fixture.AssertRepairedAsync(healthy);
    }

    private sealed class Fixture : IDisposable
    {
        public const string Head = "ref: refs/heads/review";
        private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("lovelygit-isolated-worktrees-");
        public string Main { get; }
        public string Target { get; }
        public string Admin { get; }
        private readonly string _branch;

        public Fixture(int healthy)
        {
            var main = _root.CreateSubdirectory("main");
            InitializedRepositoryTemplate.CopyInto(main);
            Main = main.FullName;
            _branch = File.ReadAllText(Path.Combine(Main, ".git", "HEAD")).Trim()["ref: refs/heads/".Length..];
            Target = _root.CreateSubdirectory("review").FullName;
            Admin = Add("review", Target);
            File.WriteAllText(Path.Combine(Target, ".git"), $"gitdir: {Admin}");
            File.WriteAllText(Path.Combine(Target, "local.txt"), "Local edits");
            for (var i = 0; i < healthy; i++) Add($"other-{i}", Path.Combine(_root.FullName, $"portable-{i}"));
        }

        public string Add(string name, string target)
        {
            var admin = Directory.CreateDirectory(Path.Combine(Main, ".git", "worktrees", name)).FullName;
            File.WriteAllText(Path.Combine(admin, "HEAD"), Head);
            File.WriteAllText(Path.Combine(admin, "gitdir"), Path.Combine(target, ".git"));
            File.WriteAllText(Path.Combine(admin, "commondir"), "../..");
            return admin;
        }

        public async Task AssertHealthyAsync(int healthy)
        {
            var refs = await RepositoryRefsService.ReadAsync(Main, default);
            Assert.Equal(_branch, refs.CurrentBranchName);
            Assert.Contains(refs.Refs, item => item.Name == _branch);
            Assert.Equal(Main, Assert.Single(refs.Worktrees, item => item.IsCurrent).Path);
            Assert.DoesNotContain(refs.Worktrees, item => item.Path == Target);
            Assert.Equal(1 + healthy, refs.Worktrees.Count);
        }

        public async Task AssertRepairedAsync(int healthy)
        {
            var refs = await RepositoryRefsService.ReadAsync(Main, default);
            Assert.Equal(2 + healthy, refs.Worktrees.Count);
            Assert.Equal("review", Assert.Single(refs.Worktrees, item => item.Path == Target).BranchName);
            Assert.Equal("Local edits", File.ReadAllText(Path.Combine(Target, "local.txt")));
            Assert.Equal($"gitdir: {Admin}", File.ReadAllText(Path.Combine(Target, ".git")));
        }

        public void Dispose() => RepositoryTemplateLifetime.DeleteDirectory(_root);
    }
}
