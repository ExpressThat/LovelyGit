using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.Patches;
using LovelyGit.Tests.Git.WorkingTree;

namespace LovelyGit.Tests.Git.Patches;

public sealed class PatchReviewTests
{
    private const string Patch = "--- /dev/null\n+++ b/accepted.txt\n@@ -0,0 +1 @@\n+chosen\n";

    [Theory]
    [InlineData("patch replaced")]
    [InlineData("checkout replaced")]
    [InlineData("offline after apply")]
    [InlineData("cancel")]
    public async Task RecheckDoesNotRedirectGitToAnotherFileOrCheckout(string scenario)
    {
        using var directory = TemporaryDirectory.Create("lovelygit-apply-race-");
        var root = Directory.CreateDirectory(Path.Combine(directory.Path, "repo"));
        InitializedRepositoryTemplate.CopyInto(root);
        var patch = Path.Combine(directory.Path, "example.patch");
        File.WriteAllText(patch, Patch);
        var file = Path.Combine(root.FullName, "accepted.txt");
        var index = Path.Combine(root.FullName, ".git", "index");
        var before = File.ReadAllBytes(index);
        var checkout = TestCheckout.At(root.FullName);
        var paths = await checkout(default);
        var preview = await PatchPreviewService.ReadAsync(patch, default, paths);
        Assert.NotNull(preview.ReviewId);
        var checks = 0;
        using var cancellation = new CancellationTokenSource();
        ResolveSavedCheckout resolve = token =>
        {
            if (++checks == 2)
            {
                switch (scenario)
                {
                    case "patch replaced":
                        File.WriteAllText(patch, Patch.Replace("chosen", "hidden"));
                        break;
                    case "checkout replaced":
                        return ValueTask.FromResult(paths with { WorkTreeDirectory = directory.Path });
                    case "cancel":
                        cancellation.Cancel();
                        break;
                }
            }
            if (scenario == "offline after apply" && File.Exists(file))
                throw new IOException("Drive offline");
            return checkout(token);
        };

        var service = new PatchApplyService(new GitCliService());
        var error = await Record.ExceptionAsync(() =>
            service.ApplyAsync(resolve, patch, preview.ReviewId, false, false, cancellation.Token));

        Assert.False(File.Exists(Path.Combine(directory.Path, "accepted.txt")));
        Assert.Equal(before, File.ReadAllBytes(index));
        if (scenario == "patch replaced")
        {
            Assert.Null(error);
            Assert.Equal("chosen\n", File.ReadAllText(file));
            Assert.Contains("hidden", File.ReadAllText(patch));
        }
        else if (scenario == "offline after apply")
        {
            Assert.Contains("Git may have changed", Assert.IsType<InvalidOperationException>(error).Message);
            Assert.Equal("chosen\n", File.ReadAllText(file));
        }
        else
        {
            Assert.False(File.Exists(file));
            if (scenario == "cancel") Assert.IsAssignableFrom<OperationCanceledException>(error);
            else Assert.Contains("checkout changed", Assert.IsType<InvalidOperationException>(error).Message);
        }
    }

    [Theory]
    [InlineData("other branch")]
    [InlineData("detached")]
    [InlineData("new commit")]
    public async Task ReviewedPatchCannotFollowAHeadChangeAtHandoff(string change)
    {
        using var temp = TemporaryDirectory.Create("lovelygit-patch-head-");
        var root = Directory.CreateDirectory(Path.Combine(temp.Path, "checkout"));
        var head = InitializedRepositoryTemplate.CopyInto(root);
        var patch = Path.Combine(temp.Path, "change.patch");
        File.WriteAllText(patch, Patch);
        var checkout = TestCheckout.At(root.FullName);
        var paths = await checkout(default);
        var preview = await PatchPreviewService.ReadAsync(patch, default, paths);
        var git = new GitCliService();
        var headFile = Path.Combine(root.FullName, ".git", "HEAD");
        var index = Path.Combine(root.FullName, ".git", "index");
        var before = File.ReadAllBytes(index);
        var checks = 0;
        ResolveSavedCheckout move = async token =>
        {
            if (++checks == 2)
            {
                switch (change)
                {
                    case "other branch":
                        File.WriteAllText(Path.Combine(root.FullName, ".git", "refs", "heads", "other"), head + "\n");
                        File.WriteAllText(headFile, "ref: refs/heads/other\n");
                        break;
                    case "detached":
                        File.WriteAllText(headFile, head + "\n");
                        break;
                    default:
                        await git.ExecuteBufferedAsync(["commit", "--allow-empty", "-m", "Next"], root.FullName);
                        before = File.ReadAllBytes(index);
                        break;
                }
            }
            return await checkout(token);
        };

        var service = new PatchApplyService(git);
        var error = await Record.ExceptionAsync(() => service.ApplyAsync(move, patch, preview.ReviewId, true, false, default));
        Assert.False(File.Exists(Path.Combine(root.FullName, "accepted.txt")));
        Assert.Equal(before, File.ReadAllBytes(index));
        Assert.Contains("changed", Assert.IsType<InvalidOperationException>(error).Message);

        var fresh = await PatchPreviewService.ReadAsync(patch, default, paths);
        Assert.NotEqual(preview.ReviewId, fresh.ReviewId);
        await service.ApplyAsync(checkout, patch, fresh.ReviewId, true, false, default);
        Assert.Equal("chosen\n", File.ReadAllText(Path.Combine(root.FullName, "accepted.txt")));
    }

    [Fact]
    public async Task SizeLimitAppliesWhenSelectingAndWhenReopening()
    {
        using var directory = TemporaryDirectory.Create("lovelygit-apply-size-");
        var root = Directory.CreateDirectory(Path.Combine(directory.Path, "repo"));
        InitializedRepositoryTemplate.CopyInto(root);
        var patch = Path.Combine(directory.Path, "large.patch");
        File.WriteAllText(patch, Patch);
        var checkout = TestCheckout.At(root.FullName);
        var preview = await PatchPreviewService.ReadAsync(patch, default, await checkout(default));
        using (var stream = File.OpenWrite(patch)) stream.SetLength(20 * 1024 * 1024 + 1);
        var service = new PatchApplyService(new GitCliService());
        var before = File.ReadAllBytes(Path.Combine(root.FullName, ".git", "index"));

        var apply = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ApplyAsync(checkout, patch, preview.ReviewId, true, false, default));
        var read = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            PatchPreviewService.ReadAsync(patch, default));
        Assert.Contains("20 MB", apply.Message);
        Assert.Equal(read.Message, apply.Message);
        Assert.False(File.Exists(Path.Combine(root.FullName, "accepted.txt")));
        Assert.Equal(before, File.ReadAllBytes(Path.Combine(root.FullName, ".git", "index")));
    }
}
