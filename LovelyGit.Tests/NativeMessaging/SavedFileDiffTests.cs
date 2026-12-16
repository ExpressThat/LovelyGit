using ExpressThat.LovelyGit.Services.Git.CommitGraph;
using ExpressThat.LovelyGit.Services.Git.CommitGraph.Models;
using ExpressThat.LovelyGit.Services.NativeMessaging;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.CommitGraph;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;
using LovelyGit.Tests.Data;
using LovelyGit.Tests.Git;
using LovelyGit.Tests.Git.CommitGraph;

namespace LovelyGit.Tests.NativeMessaging;

[Collection(SavedCommandCollection.Name)]
public sealed class SavedFileDiffTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task CachedDiffCannotCrossACheckoutChange(bool during, bool replace)
    {
        using var fixture = new KnownRepositoryFixture();
        var root = fixture.RepositoryPath;
        var hash = InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(root));
        var saved = await fixture.Repositories.RegisterAsync(root);
        var away = Path.Combine(fixture.RootPath, "moved");
        void Move()
        {
            Directory.Move(root, away);
            if (replace) InitializedRepositoryTemplate.CopyInto(Directory.CreateDirectory(root));
        }
        var cached = new CommitFileDiffResponse { CommitHash = hash, Path = "selected.txt", Status = "Added" };
        var reads = 0;
        using var service = new CommitFileDiffService(new FakeCache
        {
            Get = () =>
            {
                if (++reads == 1 && during) Move();
                return cached;
            },
        }, true);
        var resolver = new GetCommitFileDiffCommandResolver(fixture.Repositories, service);
        var args = new GetCommitFileDiffCommandArguments { RepositoryId = saved.Id, CommitHash = hash, Path = cached.Path };
        if (!during) Move();
        var response = await Read(resolver, args);
        CheckFailure(response, replace ? "different checkout" : "saved folder");
        Assert.Equal(during ? 1 : 0, reads);
        Assert.Equal(replace, Directory.Exists(root));
        if (replace) Directory.Move(root, Path.Combine(fixture.RootPath, "replacement"));
        Directory.Move(away, root);
        var retry = Assert.IsType<CommandResponse<CommitFileDiffResponse>>(await Read(resolver, args));
        Assert.True(retry.IsSuccess);
        Assert.Same(cached, retry.Result);
        await fixture.Repositories.RemoveAsync(saved.Id);
        CheckFailure(await Read(resolver, args), "no longer in your saved list");
    }

    [Fact]
    public async Task InvalidComparisonAndPathsAreRejectedBeforeRepositoryLookup()
    {
        using var fixture = new KnownRepositoryFixture();
        using var service = new CommitFileDiffService(null!);
        var resolver = new GetCommitFileDiffCommandResolver(fixture.Repositories, service);
        var hash = new string('a', 40);
        var args = new GetCommitFileDiffCommandArguments { RepositoryId = Guid.NewGuid(), CommitHash = hash, Path = "one" };
        CheckFailure(await Read(resolver, args with { RepositoryId = Guid.Empty }), "RepositoryId");
        CheckFailure(await Read(resolver, args with { CommitHash = null! }), "CommitHash");
        CheckFailure(await Read(resolver, args with { Path = null! }), "Path");
        CheckFailure(await Read(resolver, args with { Path = "a\0b" }), "Path");
        CheckFailure(await Read(resolver, args with { OldPath = "a\0b" }), "OldPath");
        CheckFailure(await Read(resolver, args with { ParentIndex = -1 }), "ParentIndex");
        CheckFailure(await Read(resolver, args with { ComparisonCommitHash = "bad" }), "ComparisonCommitHash");
        CheckFailure(await Read(resolver, args with { ComparisonCommitHash = new string('b', 64) }), "ComparisonCommitHash");
        CheckFailure(await Read(resolver, args with { ComparisonCommitHash = hash, ParentIndex = 1 }), "ParentIndex");
        CheckFailure(await Read(resolver, args with { ViewMode = (CommitDiffViewMode)20 }), "ViewMode");
        Assert.Empty(Directory.EnumerateFileSystemEntries(fixture.RepositoryPath));
    }

    private static void CheckFailure(CommandResponseBase response, string message)
    {
        Assert.False(response.IsSuccess);
        Assert.Equal("file-diff", response.CommandUniqueId);
        Assert.Equal(NativeMessageType.GetCommitFileDiff, response.CommandType);
        Assert.Contains(message, response.ErrorMessage);
    }

    private static Task<CommandResponseBase> Read(GetCommitFileDiffCommandResolver resolver,
        GetCommitFileDiffCommandArguments args) =>
        resolver.Resolve(new NativeCommand<GetCommitFileDiffCommandArguments>
        {
            CommandUniqueId = "file-diff",
            CommandType = NativeMessageType.GetCommitFileDiff,
            Arguments = args,
        });
}
