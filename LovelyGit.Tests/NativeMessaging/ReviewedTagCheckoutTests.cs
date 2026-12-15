using ExpressThat.LovelyGit.Services.Git.Checkout;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using ExpressThat.LovelyGit.Services.NativeMessaging;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.Checkout;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;
using LovelyGit.Tests.Data;
using LovelyGit.Tests.Git;
using LovelyGit.Tests.Git.Cli;

namespace LovelyGit.Tests.NativeMessaging;

[Collection(SavedCheckoutCollection.Name)]
public sealed class ReviewedTagCheckoutTests
{
    [Fact]
    public async Task MovedTagCannotRedirectTheConfirmedCheckoutAndRestoringItAllowsRetry()
    {
        using var fixture = new KnownRepositoryFixture();
        using var repository = TemporaryRemoteGitRepository.CreateForLocalBranches();
        var root = repository.ClonePath;
        var saved = await fixture.Repositories.RegisterAsync(root);
        var resolver = new CheckoutTagCommandResolver(
            new GitCheckoutCommandService(repository.GitCliService), fixture.Repositories);
        var git = Path.Combine(root, ".git");
        var head = await new HeadCommitMessageService().GetAsync(root, default);
        var other = Assert.IsType<string>(head.FirstParentHash);
        var command = new NativeCommand<CheckoutTagCommandArguments>
        {
            CommandUniqueId = "checkout-tag",
            CommandType = NativeMessageType.CheckoutTag,
            Arguments = new() { RepositoryId = saved.Id, TagName = "harbor", ExpectedCommitHash = head.Hash },
        };
        var index = File.ReadAllBytes(Path.Combine(git, "index"));
        var preview = new ReviewTagCheckoutCommandResolver(fixture.Repositories);
        Task<CommandResponseBase> Review() => preview.Resolve(new NativeCommand<ReviewTagCheckoutCommandArguments>
        {
            CommandUniqueId = "review",
            CommandType = NativeMessageType.ReviewTagCheckout,
            Arguments = new() { RepositoryId = saved.Id, TagName = "harbor", SelectedObjectHash = head.Hash },
        });
        var missing = await Review();
        Assert.False(missing.IsSuccess);
        Assert.Contains("unavailable", missing.ErrorMessage);
        RemoteRepositoryTemplate.WriteRef(git, "refs/tags/harbor", other);
        var moved = await Review();
        Assert.False(moved.IsSuccess);
        Assert.Contains("moved", moved.ErrorMessage);
        var stale = await resolver.Resolve(command);

        Assert.False(stale.IsSuccess);
        Assert.Contains("harbor", stale.ErrorMessage);
        Assert.Contains("moved", stale.ErrorMessage);
        Assert.Equal("ref: refs/heads/master", File.ReadAllText(Path.Combine(git, "HEAD")).Trim());
        Assert.Equal(head.Hash, repository.Head(root));
        Assert.Equal(index, File.ReadAllBytes(Path.Combine(git, "index")));
        Assert.Equal("initial", File.ReadAllText(Path.Combine(root, "local.txt")));
        Assert.Equal(other, File.ReadAllText(Path.Combine(git, "refs", "tags", "harbor")).Trim());

        RemoteRepositoryTemplate.WriteRef(git, "refs/tags/harbor", head.Hash);
        var restored = Assert.IsType<CommandResponse<TagCheckoutReview>>(await Review());
        Assert.True(restored.IsSuccess);
        Assert.Equal(head.Hash, restored.Result?.CommitHash);
        Assert.Equal(head.Title, restored.Result?.Subject);
        Assert.Equal("ref: refs/heads/master", File.ReadAllText(Path.Combine(git, "HEAD")).Trim());
        Assert.Equal(index, File.ReadAllBytes(Path.Combine(git, "index")));
        var retry = await resolver.Resolve(command);
        Assert.True(retry.IsSuccess, retry.ErrorMessage);
        Assert.Equal(head.Hash, File.ReadAllText(Path.Combine(git, "HEAD")).Trim());
        Assert.Equal("initial", File.ReadAllText(Path.Combine(root, "local.txt")));
    }
}
