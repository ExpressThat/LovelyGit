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
                service.RemoveAsync(main, linked, expected, force: true, CancellationToken.None));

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

    [Fact]
    public async Task PrecancelledRemovalDoesNotReadTheCheckout()
    {
        var service = new GitWorktreeCommandService(new GitOperationService(new GitCliService()));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            service.RemoveAsync("", "", null, force: true, new CancellationToken(true)));
    }
}
