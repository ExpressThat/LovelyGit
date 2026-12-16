using ExpressThat.LovelyGit.Services.Git.SparseCheckout;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using LovelyGit.Tests.Git.WorkingTree;

namespace LovelyGit.Tests.Git.SparseCheckout;

public sealed class SparseCommandOutcomeTests
{
    private readonly WorkingTreeWatcherSuppressionCoordinator _watchers = new();
    private readonly Guid _id = Guid.NewGuid();

    [Theory]
    [InlineData("before")]
    [InlineData("scan")]
    [InlineData("launch")]
    public async Task CancellationDoesNotWriteOrLeaveNotificationsDisabled(string stage)
    {
        using var root = TemporaryDirectory.Create("lovelygit-sparse-cancel-");
        var git = Directory.CreateDirectory(Path.Combine(root.Path, ".git"));
        var checkouts = 0;
        var scans = 0;
        var writes = 0;
        using var source = new CancellationTokenSource();
        var resolve = TestCheckout.At(root.Path);
        if (stage == "before") source.Cancel();
        var service = new GitSparseCheckoutCommandService(new NativeSparseCheckoutReader(),
            (_, _, _) =>
            {
                scans++;
                if (stage == "scan") source.Cancel();
                return Task.CompletedTask;
            },
            (_, _, _, _) =>
            {
                writes++;
                return Task.CompletedTask;
            });
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            service.ExecuteAsync(async token =>
            {
                checkouts++;
                var paths = await resolve(token);
                if (stage == "launch" && checkouts == 2) source.Cancel();
                return paths;
            }, SparseCheckoutAction.Set, true, "docs", source.Token, () => _watchers.Suppress(_id)));
        Assert.False(_watchers.IsSuppressed(_id));
        Assert.Equal(stage == "before" ? 0 : 1, scans);
        Assert.Equal(stage == "before" ? 0 : stage == "scan" ? 1 : 2, checkouts);
        Assert.Equal(0, writes);
        Assert.Empty(git.EnumerateFileSystemInfos());
    }

    [Theory]
    [InlineData("no change", "differs")]
    [InlineData("wrong mode", "differs")]
    [InlineData("unreadable", "could not be read")]
    [InlineData("replaced", "may have changed")]
    public async Task ZeroExitRequiresAVerifiedResultFromTheOriginalCheckout(string outcome, string detail)
    {
        using var root = TemporaryDirectory.Create("lovelygit-sparse-refresh-");
        using var replacement = TemporaryDirectory.Create("lovelygit-sparse-replaced-");
        var git = Directory.CreateDirectory(Path.Combine(root.Path, ".git"));
        var other = Directory.CreateDirectory(Path.Combine(replacement.Path, ".git"));
        var writes = 0;
        var reads = 0;
        var resolve = TestCheckout.At(root.Path);
        var changed = TestCheckout.At(replacement.Path);
        using var cancelled = new CancellationTokenSource();
        FileStream? locked = null;
        var service = new GitSparseCheckoutCommandService(new NativeSparseCheckoutReader(),
            (_, _, _) => throw new InvalidOperationException("Unnecessary scan for pattern mode"),
            (_, _, _, _) =>
            {
                writes++;
                if (outcome != "no change")
                {
                    var info = git.CreateSubdirectory("info");
                    var path = Path.Combine(info.FullName, "sparse-checkout");
                    File.WriteAllText(path, "/docs/");
                    File.WriteAllText(Path.Combine(git.FullName, "config"),
                        $"[core]\nsparseCheckout = true\nsparseCheckoutCone = {outcome == "wrong mode"}\n");
                    if (outcome == "unreadable")
                        locked = File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
                }
                cancelled.Cancel();
                return Task.CompletedTask;
            });
        try
        {
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                service.ExecuteAsync(token => ++reads == 4 && outcome == "replaced" ? changed(token) : resolve(token),
                    SparseCheckoutAction.Set, false, "/docs/", cancelled.Token, () => _watchers.Suppress(_id)));
            Assert.Contains(detail, error.Message);
            Assert.Contains("before retrying", error.Message);
            Assert.Equal(1, writes);
            Assert.False(_watchers.IsSuppressed(_id));
            Assert.Empty(other.EnumerateFileSystemInfos());
        }
        finally
        {
            locked?.Dispose();
        }
    }
}
