using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.Tags;
using ExpressThat.LovelyGit.Services.NativeMessaging;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.Tags;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;
using LovelyGit.Tests.Data;
using LovelyGit.Tests.Git.Cli;

namespace LovelyGit.Tests.NativeMessaging;

[Collection(SavedCheckoutCollection.Name)]
public sealed class SavedTagCreationTests
{
    [Theory]
    [InlineData(false, "saved folder")]
    [InlineData(true, "different checkout")]
    public async Task CheckoutMustStillMatchAfterNativeCommitLookup(bool replace, string error)
    {
        using var fixture = new KnownRepositoryFixture();
        using var repo = TemporaryRemoteGitRepository.CreateForLocalBranches();
        using var other = TemporaryRemoteGitRepository.CreateForLocalBranches();
        var store = fixture.Repositories;
        var root = repo.ClonePath;
        var parked = Path.Combine(fixture.RootPath, "parked");
        var saved = await store.RegisterAsync(root);
        var head = repo.Head(root);
        Assert.Equal(head, other.Head(other.ClonePath));
        var tags = new GitTagCommandService((_, _, _, _, _) => throw new Xunit.Sdk.XunitException("Started Git"));
        var checkedOnce = false;

        try
        {
            var failure = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                store.WithVerifiedCheckoutAsync(saved.Id, resolve =>
                {
                    ValueTask<GitRepositoryPaths> SwapBeforeWrite(CancellationToken token)
                    {
                        if (checkedOnce)
                        {
                            Directory.Move(root, parked);
                            if (replace) Directory.Move(other.ClonePath, root);
                        }
                        checkedOnce = true;
                        return resolve(token);
                    }

                    return tags.CreateTagAsync(SwapBeforeWrite, "harbor", head, false, false, null, default);
                }));
            Assert.Contains(error, failure.Message);
            Assert.Equal(replace, Directory.Exists(root));
        }
        finally
        {
            if (Directory.Exists(root) && !Directory.Exists(other.ClonePath)) Directory.Move(root, other.ClonePath);
            if (Directory.Exists(parked)) Directory.Move(parked, root);
        }

        Assert.False(repo.HasRef(root, "refs/tags/harbor"));
        Assert.False(other.HasRef(other.ClonePath, "refs/tags/harbor"));
        Assert.Equal(saved, await store.FindByIdAsync(saved.Id));
        await store.RemoveAsync(saved.Id);
        Assert.Empty(await store.GetAllAsync());
    }

    [Fact]
    public async Task SigningReservesOnlyThisCheckoutUntilFailureThenAllowsRetry()
    {
        using var fixture = new KnownRepositoryFixture();
        using var repo = TemporaryRemoteGitRepository.CreateForLocalBranches();
        using var other = TemporaryRemoteGitRepository.CreateForLocalBranches();
        var store = fixture.Repositories;
        var root = repo.ClonePath;
        var saved = await store.RegisterAsync(root);
        var unrelated = await store.RegisterAsync(other.ClonePath);
        var head = repo.Head(root);
        var args = new CreateTagAtCommitCommandArguments
        {
            RepositoryId = saved.Id,
            TagName = "harbor",
            CommitHash = head,
            IsAnnotated = true,
            Sign = true,
            Message = "Release",
        };
        var command = new NativeCommand<CreateTagAtCommitCommandArguments>
        {
            CommandUniqueId = "sign",
            CommandType = NativeMessageType.CreateTagAtCommit,
            Arguments = args,
        };
        var blocked = new GitTagCommandService(async (_, arguments, directory, _, _) =>
        {
            Assert.Equal(root, directory);
            Assert.Equal(["tag", "--sign", "--message", "Release", "--", "harbor", head], arguments);
            var removal = await Assert.ThrowsAsync<InvalidOperationException>(() => store.RemoveAsync(saved.Id));
            Assert.Contains("already running", removal.Message);
            var commit = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                store.CommitAsync(saved.Id, _ => Task.CompletedTask));
            Assert.Contains("already running", commit.Message);
            await store.RemoveAsync(unrelated.Id);
            throw new InvalidOperationException("Signing cancelled");
        });

        var failed = await new CreateTagAtCommitCommandResolver(blocked, store).Resolve(command);
        Assert.False(failed.IsSuccess);
        Assert.Equal("Signing cancelled", failed.ErrorMessage);
        Assert.False(repo.HasRef(root, "refs/tags/harbor"));
        Assert.Equal(saved, Assert.Single(await store.GetAllAsync()));
        var real = new GitTagCommandService(new GitOperationService(repo.GitCliService));
        var retry = await new CreateTagAtCommitCommandResolver(real, store).Resolve(
            command with { Arguments = args with { Sign = false, IsAnnotated = false } });
        Assert.True(retry.IsSuccess, retry.ErrorMessage);
        Assert.Equal(head, File.ReadAllText(Path.Combine(root, ".git", "refs", "tags", "harbor")).Trim());
        Assert.False(other.HasRef(other.ClonePath, "refs/tags/harbor"));
    }
}
