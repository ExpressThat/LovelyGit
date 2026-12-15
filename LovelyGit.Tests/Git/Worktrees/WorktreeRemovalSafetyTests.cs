using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.Worktrees;

namespace LovelyGit.Tests.Git.Worktrees;

public sealed class WorktreeRemovalSafetyTests
{
    [Theory]
    [InlineData("switched", "HEAD changed")]
    [InlineData("detached", "HEAD changed")]
    [InlineData("locked", "Unlock")]
    [InlineData("missing", "missing or was replaced")]
    [InlineData("replaced", "no longer points")]
    [InlineData("other-admin", "no longer points")]
    [InlineData("no-head", "review the checkout")]
    public async Task ForceCannotOverrideAnInvalidTarget(string scenario, string message)
    {
        var root = Directory.CreateTempSubdirectory("lovelygit-worktree-check-");
        try
        {
            var main = Directory.CreateDirectory(Path.Combine(root.FullName, "main")).FullName;
            var git = Directory.CreateDirectory(Path.Combine(main, ".git")).FullName;
            var admin = Directory.CreateDirectory(Path.Combine(git, "worktrees", "review")).FullName;
            var linked = Directory.CreateDirectory(Path.Combine(root.FullName, "review")).FullName;
            var file = Path.Combine(linked, "keep.txt");
            var pointer = Path.Combine(linked, ".git");
            const string branchHead = "ref: refs/heads/review";
            var expected = scenario switch
            {
                "no-head" => null,
                "switched" => "ref: refs/heads/previous",
                "detached" => new string('b', 40),
                _ => branchHead,
            };
            var head = scenario == "detached" ? new string('a', 40) : branchHead;
            File.WriteAllText(file, "Local work");
            File.WriteAllText(Path.Combine(admin, "HEAD"), head);
            File.WriteAllText(Path.Combine(admin, "gitdir"), pointer);
            File.WriteAllText(Path.Combine(admin, "commondir"), scenario == "replaced" ? main : git);
            if (scenario == "locked") File.WriteAllText(Path.Combine(admin, "locked"), "Offline");
            if (scenario != "missing")
            {
                var actual = scenario == "other-admin" ? git : admin;
                File.WriteAllText(pointer, $"gitdir: {actual}");
            }

            var service = new GitWorktreeCommandService(new GitOperationService(new GitCliService()));
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                service.RemoveAsync(TestCheckout.At(main), linked, expected, force: true, CancellationToken.None));

            Assert.Contains(message, error.Message);
            Assert.Equal("Local work", File.ReadAllText(file));
            Assert.Equal(head, File.ReadAllText(Path.Combine(admin, "HEAD")));
            Assert.Equal(pointer, File.ReadAllText(Path.Combine(admin, "gitdir")));
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData("lock", "backlink", "registration changed")]
    [InlineData("unlock", "backlink", "registration changed")]
    [InlineData("remove", "backlink", "registration changed")]
    [InlineData("remove", "branch", "HEAD or lock changed")]
    [InlineData("remove", "locked", "HEAD or lock changed")]
    [InlineData("remove", "missing", "missing or was replaced")]
    public async Task MutationsCheckTheRegistrationAgainAfterSourceVerification(
        string action, string change, string message)
    {
        using var root = WorkingTree.TemporaryDirectory.Create("lovelygit-worktree-recheck-");
        var main = Directory.CreateDirectory(Path.Combine(root.Path, "main"));
        InitializedRepositoryTemplate.CopyInto(main);
        var git = Path.Combine(main.FullName, ".git");
        var admin = Directory.CreateDirectory(Path.Combine(git, "worktrees", "review")).FullName;
        var target = Directory.CreateDirectory(Path.Combine(root.Path, "review")).FullName;
        var pointer = Path.Combine(target, ".git");
        var backlink = Path.Combine(admin, "gitdir");
        var head = Path.Combine(admin, "HEAD");
        var locked = Path.Combine(admin, "locked");
        var local = Path.Combine(target, "local");
        const string expected = "ref: refs/heads/review";
        File.WriteAllText(pointer, $"gitdir: {admin}");
        File.WriteAllText(backlink, pointer);
        File.WriteAllText(Path.Combine(admin, "commondir"), git);
        File.WriteAllText(head, expected);
        File.WriteAllText(local, "preserve");
        if (action == "unlock") File.WriteAllText(locked, "hold");
        var checks = 0;
        ResolveSavedCheckout resolve = token =>
        {
            if (++checks == 2)
            {
                switch (change)
                {
                    case "backlink":
                        File.WriteAllText(backlink, Path.Combine(root.Path, "other", ".git"));
                        break;
                    case "branch":
                        File.WriteAllText(head, "ref: refs/heads/other");
                        break;
                    case "locked":
                        File.WriteAllText(locked, "hold");
                        break;
                    case "missing":
                        File.Delete(pointer);
                        break;
                }
            }
            return TestCheckout.At(main.FullName)(token);
        };
        var commands = new GitWorktreeCommandService(null!);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => action switch
        {
            "lock" => commands.LockAsync(resolve, target, "offline", default),
            "unlock" => commands.UnlockAsync(resolve, target, default),
            _ => commands.RemoveAsync(resolve, target, expected, true, default),
        });

        Assert.Contains(message, error.Message);
        Assert.Equal("preserve", File.ReadAllText(local));
        Assert.Equal(action == "unlock" || change == "locked", File.Exists(locked));
        Assert.Equal(change == "branch" ? "ref: refs/heads/other" : expected, File.ReadAllText(head));
        Assert.Equal(change != "missing", File.Exists(pointer));
    }

    [Fact]
    public async Task PrecancelledRemovalDoesNotReadTheCheckout()
    {
        var service = new GitWorktreeCommandService(new GitOperationService(new GitCliService()));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            service.RemoveAsync(TestCheckout.At(""), "", null, force: true, new CancellationToken(true)));
    }
}
