using ExpressThat.LovelyGit.Services.Dialogs;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.Patches;
using ExpressThat.LovelyGit.Services.NativeMessaging;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.WorkingTree;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;
using LovelyGit.Tests.Git;

namespace LovelyGit.Tests.Data;

[Collection(SavedCheckoutCollection.Name)]
public sealed class PatchTabBoundaryTests
{
    private static readonly string Patch = """
        diff --git a/review.txt b/review.txt
        new file mode 100644
        --- /dev/null
        +++ b/review.txt
        @@ -0,0 +1 @@
        +chosen
        """.ReplaceLineEndings("\n") + "\n";

    [Theory]
    [InlineData("edited", "changed")]
    [InlineData("deleted", "no longer exists")]
    [InlineData("unreviewed", "review")]
    [InlineData("other checkout", "changed")]
    [InlineData("missing tab", "no longer in your saved list")]
    [InlineData("empty id", "RepositoryId")]
    [InlineData("busy", "already running")]
    [InlineData("offline", "reach the saved folder")]
    [InlineData("replaced", "different checkout")]
    public async Task StaleApplyDoesNotWriteFilesOrIndexAndAllowsFreshReview(string issue, string expected)
    {
        using var fixture = new KnownRepositoryFixture();
        var root = fixture.RepositoryPath;
        InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(root));
        var saved = await fixture.Repositories.RegisterAsync(root);
        var patch = Path.Combine(fixture.RootPath, "review.patch");
        File.WriteAllText(patch, Patch);
        var picker = new Picker(() => patch);
        var choose = new ChoosePatchFileCommandResolver(new PatchPreviewService(picker), fixture.Repositories);
        var apply = new ApplyPatchCommandResolver(fixture.Repositories, new PatchApplyService(new GitCliService()));
        var preview = await PreviewAsync(choose, saved.Id);
        var request = Request(saved.Id, patch, preview.ReviewId);
        var elsewhere = Path.Combine(fixture.RootPath, "other");
        var original = root;
        var before = Index(root);
        byte[]? otherBefore = null;
        switch (issue)
        {
            case "edited":
                var stamp = File.GetLastWriteTimeUtc(patch);
                File.WriteAllText(patch, Patch.Replace("chosen", "hidden"));
                File.SetLastWriteTimeUtc(patch, stamp);
                break;
            case "deleted":
                File.Delete(patch);
                break;
            case "unreviewed":
                request.Arguments!.ReviewId = null;
                break;
            case "other checkout":
                InitializedRepositoryTemplate.CopyInto(Directory.CreateDirectory(elsewhere));
                otherBefore = Index(elsewhere);
                request.Arguments!.RepositoryId = (await fixture.Repositories.RegisterAsync(elsewhere)).Id;
                break;
            case "missing tab":
                request.Arguments!.RepositoryId = Guid.NewGuid();
                break;
            case "empty id":
                request.Arguments!.RepositoryId = Guid.Empty;
                break;
            case "offline":
            case "replaced":
                Directory.Move(root, elsewhere);
                original = elsewhere;
                if (issue == "replaced")
                {
                    InitializedRepositoryTemplate.CopyInto(Directory.CreateDirectory(root));
                    otherBefore = Index(root);
                }
                break;
        }

        if (issue == "busy")
            await fixture.Repositories.CommitAsync(saved.Id, _ => AssertRejectedAsync());
        else
            await AssertRejectedAsync();

        async Task AssertRejectedAsync()
        {
            var response = await apply.Resolve(request);
            Assert.False(File.Exists(Path.Combine(original, "review.txt")));
            Assert.Equal(before, Index(original));
            if (otherBefore != null)
            {
                var other = original == root ? elsewhere : root;
                Assert.False(File.Exists(Path.Combine(other, "review.txt")));
                Assert.Equal(otherBefore, Index(other));
            }
            Assert.False(response.IsSuccess);
            Assert.Equal(request.CommandType, response.CommandType);
            Assert.Equal(request.CommandUniqueId, response.CommandUniqueId);
            Assert.Contains(expected, response.ErrorMessage, StringComparison.OrdinalIgnoreCase);
        }

        if (issue == "replaced") Directory.Move(root, Path.Combine(fixture.RootPath, "replacement"));
        if (original != root)
        {
            Assert.False(Directory.Exists(root));
            Directory.Move(elsewhere, root);
        }
        File.WriteAllText(patch, Patch);
        var latest = await PreviewAsync(choose, saved.Id);
        var result = await apply.Resolve(Request(saved.Id, patch, latest.ReviewId));
        Assert.True(result.IsSuccess, result.ErrorMessage);
        Assert.Equal("chosen\n", File.ReadAllText(Path.Combine(root, "review.txt")));
        Assert.NotEqual(before, Index(root));
    }

    [Theory]
    [InlineData("cancel")]
    [InlineData("offline")]
    [InlineData("no id")]
    [InlineData("branch changed")]
    [InlineData("deleted tab")]
    public async Task PickerCannotReturnAReviewForAnUnavailableTab(string scenario)
    {
        using var fixture = new KnownRepositoryFixture();
        var root = fixture.RepositoryPath;
        InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(root));
        var saved = await fixture.Repositories.RegisterAsync(root);
        var path = Path.Combine(fixture.RootPath, "picked.patch");
        File.WriteAllText(path, Patch);
        var invoked = false;
        var picker = new Picker(() =>
        {
            invoked = true;
            if (scenario == "cancel") return null;
            if (scenario == "branch changed")
                File.WriteAllText(Path.Combine(root, ".git", "HEAD"), "ref: refs/heads/new\n");
            else
                Directory.Move(root, Path.Combine(fixture.RootPath, "removed"));
            return path;
        });
        var choose = new ChoosePatchFileCommandResolver(new PatchPreviewService(picker), fixture.Repositories);
        var id = scenario switch
        {
            "no id" => Guid.Empty,
            "deleted tab" => Guid.NewGuid(),
            _ => saved.Id,
        };

        var response = await choose.Resolve(Selection(id));
        Assert.Equal("choose", response.CommandUniqueId);
        Assert.Equal(NativeMessageType.ChoosePatchFile, response.CommandType);
        Assert.Equal(scenario is "cancel" or "offline" or "branch changed", invoked);
        Assert.Equal(scenario != "offline", Directory.Exists(root));
        Assert.Equal(scenario == "cancel", response.IsSuccess);
        if (scenario == "cancel")
        {
            var preview = Assert.IsType<CommandResponse<PatchPreviewResponse>>(response).Result!;
            Assert.False(preview.Selected);
            Assert.Null(preview.ReviewId);
        }
        else Assert.False(string.IsNullOrEmpty(response.ErrorMessage));
        Assert.Equal(Patch, File.ReadAllText(path));
    }

    private static byte[] Index(string root) => File.ReadAllBytes(Path.Combine(root, ".git", "index"));

    private static async Task<PatchPreviewResponse> PreviewAsync(ChoosePatchFileCommandResolver choose, Guid id)
    {
        var response = await choose.Resolve(Selection(id));
        Assert.True(response.IsSuccess, response.ErrorMessage);
        var preview = Assert.IsType<CommandResponse<PatchPreviewResponse>>(response).Result!;
        Assert.Equal("review.txt", Assert.Single(preview.Files).Path);
        return preview;
    }

    private static NativeCommand<ChoosePatchFileCommandArguments> Selection(Guid id) => new()
    {
        CommandUniqueId = "choose",
        CommandType = NativeMessageType.ChoosePatchFile,
        Arguments = new ChoosePatchFileCommandArguments { RepositoryId = id },
    };

    private static NativeCommand<ApplyPatchCommandArguments> Request(Guid id, string patch, string? reviewId) => new()
    {
        CommandUniqueId = "apply",
        CommandType = NativeMessageType.ApplyPatch,
        Arguments = new ApplyPatchCommandArguments
        {
            RepositoryId = id,
            PatchPath = patch,
            StageChanges = true,
            ReviewId = reviewId,
        },
    };

    private sealed class Picker(Func<string?> pick) : IOpenFilePicker
    {
        public Task<string?> PickOpenFileAsync(string title, IReadOnlyList<string> extensions, CancellationToken token) =>
            Task.FromResult(pick());
    }
}
