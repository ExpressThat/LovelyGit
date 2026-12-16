using ExpressThat.LovelyGit.Services.Git.SparseCheckout;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using ExpressThat.LovelyGit.Services.NativeMessaging;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.SparseCheckout;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;
using LovelyGit.Tests.Data;
using LovelyGit.Tests.Git;

namespace LovelyGit.Tests.NativeMessaging;

[Collection(SavedCommandCollection.Name)]
public sealed class SparseCheckoutBoundaryTests
{
    private readonly NativeSparseCheckoutReader _reader = new();
    private readonly WorkingTreeWatcherSuppressionCoordinator _watchers = new();

    [Theory]
    [InlineData("empty", "required")]
    [InlineData("removed", "saved list")]
    [InlineData("broken", "HEAD")]
    [InlineData("missing", "saved folder")]
    [InlineData("replaced", "different checkout")]
    public async Task MissingOrInvalidCheckoutReturnsACommandFailure(string issue, string message)
    {
        using var fixture = new KnownRepositoryFixture();
        var root = fixture.RepositoryPath;
        Seed(root);
        var saved = await fixture.Repositories.RegisterAsync(root);
        var id = issue == "empty" ? Guid.Empty : saved.Id;
        if (issue == "removed") await fixture.Repositories.RemoveAsync(id);
        if (issue == "broken") File.WriteAllText(Path.Combine(root, ".git", "HEAD"), "broken");
        if (issue is "missing" or "replaced")
        {
            Directory.Move(root, Path.Combine(fixture.RootPath, "prior"));
            if (issue == "replaced") Seed(root);
        }

        var read = new GetSparseCheckoutStateCommandResolver(fixture.Repositories, _reader);
        AssertFailure(await read.Resolve(Read(id)), message, NativeMessageType.GetSparseCheckoutState);
        var calls = 0;
        var manager = Manager(fixture, (_, _, _) => { calls++; return Task.CompletedTask; },
            (_, _, _, _) => { calls++; return Task.CompletedTask; });
        AssertFailure(await manager.Resolve(Edit(id)), message);
        Assert.Equal(0, calls);
        Assert.False(_watchers.IsSuppressed(id));
        Assert.Equal(issue != "missing", Directory.Exists(root));
        Assert.False(File.Exists(Path.Combine(root, ".git", "info", "sparse-checkout")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ReplacingCheckoutDuringScanOrGitNeverReportsSuccess(bool duringScan)
    {
        using var fixture = new KnownRepositoryFixture();
        var root = fixture.RepositoryPath;
        var prior = Path.Combine(fixture.RootPath, "prior");
        Seed(root);
        var saved = await fixture.Repositories.RegisterAsync(root);
        var writes = 0;
        var manager = Manager(fixture, (_, _, _) =>
        {
            if (duringScan) Replace();
            return Task.CompletedTask;
        }, (paths, _, _, _) =>
        {
            writes++;
            File.WriteAllText(Path.Combine(paths.WorkTreeDirectory, "changed"), "updated");
            if (!duringScan) Replace();
            return Task.CompletedTask;
        });

        var response = await manager.Resolve(Edit(saved.Id));
        Assert.False(File.Exists(Path.Combine(root, "changed")));
        AssertFailure(response, "different checkout");
        if (!duringScan) Assert.Contains("may have changed", response.ErrorMessage);
        Assert.Equal(duringScan ? 0 : 1, writes);
        Assert.Equal(!duringScan, File.Exists(Path.Combine(prior, "changed")));
        Assert.False(_watchers.IsSuppressed(saved.Id));
        await fixture.Repositories.RemoveAsync(saved.Id);
        Assert.Empty(await fixture.Repositories.GetAllAsync());

        void Replace()
        {
            Directory.Move(root, prior);
            Seed(root);
        }
    }

    [Theory]
    [InlineData(SparseCheckoutAction.Set)]
    [InlineData(SparseCheckoutAction.Disable)]
    public async Task FailedOperationReleasesReservationAndRestoresWatchers(SparseCheckoutAction action)
    {
        using var fixture = new KnownRepositoryFixture();
        var root = fixture.RepositoryPath;
        Seed(root);
        var store = fixture.Repositories;
        var saved = await store.RegisterAsync(root);
        var scans = 0;
        var writes = 0;
        var manager = Manager(fixture, async (_, selection, _) =>
        {
            scans++;
            Assert.False(_watchers.IsSuppressed(saved.Id));
            Assert.Equal("docs\n", selection);
            await Assert.ThrowsAsync<InvalidOperationException>(() => store.RemoveAsync(saved.Id));
        }, async (_, _, _, _) =>
        {
            writes++;
            Assert.True(_watchers.IsSuppressed(saved.Id));
            await Assert.ThrowsAsync<InvalidOperationException>(() => store.RemoveAsync(saved.Id));
            var status = await new GetSparseCheckoutStateCommandResolver(store, _reader).Resolve(Read(saved.Id));
            Assert.True(status.IsSuccess);
            if (writes == 1) throw new IOException("index locked");
            if (action == SparseCheckoutAction.Set)
            {
                var git = Path.Combine(root, ".git");
                File.AppendAllText(Path.Combine(git, "config"), "\n[core]\nsparseCheckout=true\nsparseCheckoutCone=true\n");
                File.WriteAllText(Path.Combine(git, "info", "sparse-checkout"), "/*\n!/*/\n/docs/\n");
            }
        });
        var command = Edit(saved.Id, action);
        await store.WithVerifiedCheckoutAsync(saved.Id, async _ =>
        {
            AssertFailure(await manager.Resolve(command), "already running");
            Assert.False(_watchers.IsSuppressed(saved.Id));
        });
        Assert.Equal(0, writes);
        AssertFailure(await manager.Resolve(command), "index locked");
        Assert.False(_watchers.IsSuppressed(saved.Id));
        Assert.Equal(saved, Assert.Single(await store.GetAllAsync()));
        Assert.True((await manager.Resolve(command)).IsSuccess);
        Assert.False(_watchers.IsSuppressed(saved.Id));
        Assert.Equal(2, writes);
        Assert.Equal(action == SparseCheckoutAction.Set ? 2 : 0, scans);
        await store.RemoveAsync(saved.Id);
        Assert.Empty(await store.GetAllAsync());
    }

    private ManageSparseCheckoutCommandResolver Manager(KnownRepositoryFixture fixture,
        GitSparseCheckoutCommandService.InspectIgnored inspect, GitSparseCheckoutCommandService.Apply run) =>
        new(fixture.Repositories, new GitSparseCheckoutCommandService(_reader, inspect, run), _watchers);

    private static void Seed(string root) => InitializedRepositoryTemplate.CopyInto(Directory.CreateDirectory(root));

    private static NativeCommand<GetSparseCheckoutStateCommandArguments> Read(Guid id) => new()
    {
        CommandType = NativeMessageType.GetSparseCheckoutState,
        CommandUniqueId = "sparse",
        Arguments = new() { RepositoryId = id },
    };

    private static NativeCommand<ManageSparseCheckoutCommandArguments> Edit(Guid id,
        SparseCheckoutAction action = SparseCheckoutAction.Set) => new()
    {
        CommandType = NativeMessageType.ManageSparseCheckout,
        CommandUniqueId = "sparse",
        Arguments = new() { RepositoryId = id, ConeMode = true, Action = action,
            PatternText = action == SparseCheckoutAction.Set ? "docs" : "" },
    };

    private static void AssertFailure(CommandResponseBase response, string text,
        NativeMessageType type = NativeMessageType.ManageSparseCheckout)
    {
        Assert.False(response.IsSuccess);
        Assert.Equal("sparse", response.CommandUniqueId);
        Assert.Equal(type, response.CommandType);
        Assert.Contains(text, response.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }
}
