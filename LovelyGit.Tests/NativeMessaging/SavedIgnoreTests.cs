using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using ExpressThat.LovelyGit.Services.NativeMessaging;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.WorkingTree;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;
using LovelyGit.Tests.Data;
using LovelyGit.Tests.Git;

namespace LovelyGit.Tests.NativeMessaging;

[Collection(SavedCommandCollection.Name)]
public sealed class SavedIgnoreTests
{
    [Theory]
    [InlineData(GitIgnoreTarget.Local)]
    [InlineData(GitIgnoreTarget.Shared)]
    public async Task BusyCheckoutRejectsEditAndLaterRetryReturnsTheCorrectTarget(GitIgnoreTarget target)
    {
        using var fixture = new KnownRepositoryFixture();
        var root = fixture.RepositoryPath;
        InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(root));
        var store = fixture.Repositories;
        var entry = await store.RegisterAsync(root);
        var shared = Path.Combine(root, ".gitignore");
        var local = Path.Combine(root, ".git", "info", "exclude");
        await store.CommitAsync(entry.Id, async _ =>
        {
            var busy = await Execute(fixture, entry.Id, target);
            Assert.False(busy.IsSuccess);
            Assert.Contains("already running", busy.ErrorMessage);
            Assert.False(File.Exists(shared));
            Assert.False(File.Exists(local));
        });

        var reply = Assert.IsType<CommandResponse<GitIgnoreResult>>(await Execute(fixture, entry.Id, target));
        Assert.True(reply.IsSuccess);
        Assert.Equal("ignore", reply.CommandUniqueId);
        Assert.True(reply.Result!.Added);
        Assert.Equal(target, reply.Result.Target);
        var isShared = target == GitIgnoreTarget.Shared;
        Assert.Equal("/notes.tmp", Assert.Single(File.ReadAllLines(isShared ? shared : local)));
        Assert.False(File.Exists(isShared ? local : shared));
        if (isShared) Assert.Equal(".gitignore", Assert.Single(reply.Result.TargetChanges!.Untracked).Path);
        else Assert.Null(reply.Result.TargetChanges);

        await store.RemoveAsync(entry.Id);
        var closed = await Execute(fixture, entry.Id, target);
        Assert.False(closed.IsSuccess);
        Assert.Contains("no longer", closed.ErrorMessage);
        Assert.Single(File.ReadAllLines(isShared ? shared : local));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task StatusFailureAfterPublishingCannotTurnTheIgnoreIntoAFailedWrite(bool retry)
    {
        using var fixture = new KnownRepositoryFixture();
        var root = fixture.RepositoryPath;
        InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(root));
        var entry = await fixture.Repositories.RegisterAsync(root);
        var index = Path.Combine(root, ".git", "index");
        var ignore = Path.Combine(root, ".gitignore");
        if (retry) File.WriteAllText(ignore, "/notes.tmp\n");
        File.WriteAllText(index, "invalid index");

        var reply = Assert.IsType<CommandResponse<GitIgnoreResult>>(
            await Execute(fixture, entry.Id, GitIgnoreTarget.Shared));
        Assert.True(reply.IsSuccess);
        Assert.Equal(!retry, reply.Result!.Added);
        Assert.Null(reply.Result.TargetChanges);
        Assert.Equal("invalid index", File.ReadAllText(index));
        Assert.Equal("/notes.tmp", Assert.Single(File.ReadAllLines(ignore)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AnUnavailableTabReturnsAnErrorWithoutRecreatingOrEditingTheFolder(bool replace)
    {
        using var fixture = new KnownRepositoryFixture();
        var root = fixture.RepositoryPath;
        InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(root));
        var entry = await fixture.Repositories.RegisterAsync(root);
        var parked = Path.Combine(fixture.RootPath, "original");
        Directory.Move(root, parked);
        if (replace) InitializedRepositoryTemplate.CopyInto(Directory.CreateDirectory(root));

        var response = await Execute(fixture, entry.Id, GitIgnoreTarget.Shared);

        Assert.False(response.IsSuccess);
        Assert.Contains(replace ? "different" : "saved folder", response.ErrorMessage);
        Assert.Equal(replace, Directory.Exists(root));
        Assert.False(File.Exists(Path.Combine(root, ".gitignore")));
        Assert.False(File.Exists(Path.Combine(parked, ".gitignore")));
        await fixture.Repositories.RemoveAsync(entry.Id);
    }

    private static Task<CommandResponseBase> Execute(KnownRepositoryFixture fixture, Guid id, GitIgnoreTarget target) =>
        new IgnoreWorkingTreePathCommandResolver(
            fixture.Repositories, new GitIgnoreService(), new WorkingTreeStatusListService(new GitCliService()))
            .Resolve(new NativeCommand<IgnoreWorkingTreePathCommandArguments>
            {
                CommandUniqueId = "ignore",
                CommandType = NativeMessageType.IgnoreWorkingTreePath,
                Arguments = new() { RepositoryId = id, Path = "notes.tmp", Target = target },
            });
}
