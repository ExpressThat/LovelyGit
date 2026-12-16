using ExpressThat.LovelyGit.Services.Git.CommitGraph;
using ExpressThat.LovelyGit.Services.Git.CommitGraph.Models;
using ExpressThat.LovelyGit.Services.NativeMessaging;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.CommitGraph;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;
using LovelyGit.Tests.Data;
using LovelyGit.Tests.Git;

namespace LovelyGit.Tests.NativeMessaging;

[Collection(SavedCommandCollection.Name)]
public sealed class SavedCommitDetailsTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task CheckoutMustStillMatchAfterACacheHit(bool swap, bool duringLookup)
    {
        using var fixture = new KnownRepositoryFixture();
        var root = fixture.RepositoryPath;
        var hash = InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(root));
        var saved = await fixture.Repositories.RegisterAsync(root);
        var away = Path.Combine(fixture.RootPath, "moved");
        var reads = 0;
        var cached = new CommitDetailsResponse { Hash = hash, Subject = "Initial" };
        void Move()
        {
            Directory.Move(root, away);
            if (swap) InitializedRepositoryTemplate.CopyInto(Directory.CreateDirectory(root));
        }
        var details = new CommitDetailsService((_, _, _) =>
        {
            if (++reads == 1 && duringLookup) Move();
            return Task.FromResult<CommitDetailsResponse?>(cached);
        }, (_, _, _, _) => throw new InvalidOperationException("Unexpected write"), true);
        if (!duringLookup) Move();

        var failure = await Read(fixture, details, saved.Id, hash);
        AssertFailure(failure, swap ? "different checkout" : "saved folder");
        Assert.Equal(duringLookup ? 1 : 0, reads);
        Assert.Equal(swap, Directory.Exists(root));
        Assert.Equal(hash, File.ReadAllText(Path.Combine(away, ".git", "refs", "heads", "main")).Trim());
        if (swap) Directory.Move(root, Path.Combine(fixture.RootPath, "other"));
        Directory.Move(away, root);
        var retry = Assert.IsType<CommandResponse<CommitDetailsResponse>>(await Read(fixture, details, saved.Id, hash));
        Assert.True(retry.IsSuccess);
        Assert.Same(cached, retry.Result);
        Assert.Equal("details", retry.CommandUniqueId);
        await fixture.Repositories.RemoveAsync(saved.Id);
        AssertFailure(await Read(fixture, details, saved.Id, hash), "no longer in your saved list");
    }

    [Fact]
    public async Task InvalidRequestsDoNotStartDiscoveryOrAccessTheCache()
    {
        using var fixture = new KnownRepositoryFixture();
        var details = new CommitDetailsService((_, _, _) => throw new InvalidOperationException("Unexpected lookup"),
            (_, _, _, _) => throw new InvalidOperationException("Unexpected write"), true);
        var id = Guid.NewGuid();
        var hash = new string('a', 40);
        AssertFailure(await Read(fixture, details, Guid.Empty, hash), "RepositoryId");
        AssertFailure(await Read(fixture, details, id, null!), "CommitHash");
        AssertFailure(await Read(fixture, details, id, hash, -1), "ParentIndex");
        Assert.Empty(Directory.EnumerateFileSystemEntries(fixture.RepositoryPath));
    }

    private static void AssertFailure(CommandResponseBase result, string message)
    {
        Assert.False(result.IsSuccess);
        Assert.Equal("details", result.CommandUniqueId);
        Assert.Equal(NativeMessageType.GetCommitDetails, result.CommandType);
        Assert.Contains(message, result.ErrorMessage);
    }

    private static async Task<CommandResponseBase> Read(KnownRepositoryFixture fixture, CommitDetailsService details,
        Guid id, string hash, int parent = 0)
    {
        using var diffs = new CommitFileDiffService(null!);
        var resolver = new GetCommitDetailsCommandResolver(fixture.Repositories, details, diffs,
            new CommitGraphBackgroundWorkerOptions(false, false, false));
        return await resolver.Resolve(new NativeCommand<GetCommitDetailsCommandArguments>
        {
            CommandUniqueId = "details",
            CommandType = NativeMessageType.GetCommitDetails,
            Arguments = new() { RepositoryId = id, CommitHash = hash, ParentIndex = parent },
        });
    }
}
