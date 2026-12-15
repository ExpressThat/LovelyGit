using ExpressThat.LovelyGit.Services.Data.Repositorys;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.NativeMessaging;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.KnownRepository;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;

namespace LovelyGit.Tests.Data;

[Collection(SavedCheckoutCollection.Name)]
public sealed class CheckoutIdentityTests
{
    [Theory]
    [InlineData("folder")]
    [InlineData("metadata")]
    [InlineData("admin")]
    [InlineData("common")]
    public async Task ReplacementCannotInheritTheSavedTabEvenWithIdenticalHead(string replacement)
    {
        using var fixture = new KnownRepositoryFixture();
        var root = fixture.RepositoryPath;
        var admin = Path.Combine(fixture.RootPath, "admin");
        var common = Path.Combine(fixture.RootPath, "common");
        var metadata = Path.Combine(root, ".git");
        var linked = replacement is "admin" or "common";
        void Create()
        {
            Directory.CreateDirectory(root);
            if (linked)
            {
                File.WriteAllText(metadata, "gitdir: ../admin\n");
                Directory.CreateDirectory(admin);
                File.WriteAllText(Path.Combine(admin, "commondir"), "../common\n");
            }
            Seed(linked ? admin : metadata, linked ? common : metadata);
        }

        Create();
        var saved = await fixture.Repositories.RegisterAsync(root);
        Assert.True((await CheckAsync(fixture.Repositories, saved.Id)).IsSuccess);
        var moved = Path.Combine(fixture.RootPath, "previous");
        var target = replacement switch
        {
            "folder" => root,
            "admin" => admin,
            "common" => common,
            _ => metadata,
        };
        Directory.Move(target, moved);
        Create();
        var sentinel = Path.Combine(root, "unrelated.txt");
        File.WriteAllText(sentinel, "keep");
        fixture.Reopen();
        var reopened = fixture.Repositories;
        var failed = await CheckAsync(reopened, saved.Id);

        Assert.False(failed.IsSuccess);
        Assert.Contains("different checkout", failed.ErrorMessage);
        Assert.Equal(saved, Assert.Single(await reopened.GetAllAsync()));
        Assert.Equal(saved, await reopened.FindByPathAsync(root));
        Assert.Equal("keep", File.ReadAllText(sentinel));
        Directory.Move(target, Path.Combine(fixture.RootPath, "replacement"));
        Directory.Move(moved, target);
        Assert.True((await CheckAsync(reopened, saved.Id)).IsSuccess);
        Assert.Equal(saved, await reopened.FindByIdAsync(saved.Id));
    }

    [Theory]
    [InlineData("commit")]
    [InlineData("removeWorktree")]
    [InlineData("lookup")]
    [InlineData("optionalLookup")]
    public async Task LateCommandDoesNotReachAReplacementEvenBeforeTheWatcherFires(string action)
    {
        using var fixture = new KnownRepositoryFixture();
        var store = fixture.Repositories;
        var root = fixture.RepositoryPath;
        var metadata = Path.Combine(root, ".git");
        Seed(metadata, metadata);
        var saved = await store.RegisterAsync(root);
        var original = Path.Combine(fixture.RootPath, "original");
        Directory.Move(root, original);
        Seed(metadata, metadata);
        var marker = Path.Combine(root, "sentinel.txt");
        File.WriteAllText(marker, "untouched");
        Task Mutate()
        {
            File.WriteAllText(marker, "wrong checkout");
            return Task.CompletedTask;
        }

        var failure = await Record.ExceptionAsync(async () =>
        {
            switch (action)
            {
                case "commit": await store.CommitAsync(saved.Id, _ => Mutate()); break;
                case "removeWorktree": await store.RemoveWorktreeAsync(root, saved.Id, Mutate); break;
                case "lookup": await store.FindByIdAsync(saved.Id); break;
                case "optionalLookup": await store.TryFindByIdAsync(saved.Id); break;
            }
        });

        Assert.Equal("untouched", File.ReadAllText(marker));
        Assert.Contains("different checkout", Assert.IsType<InvalidOperationException>(failure).Message);
        Assert.Equal(saved, Assert.Single(await store.GetAllAsync()));
        await store.RemoveAsync(saved.Id);
        Assert.Empty(await store.GetAllAsync());
        var replacement = await store.RegisterAsync(root);
        Assert.NotEqual(saved.Id, replacement.Id);
        Assert.True((await CheckAsync(store, replacement.Id)).IsSuccess);
        Assert.Equal("untouched", File.ReadAllText(marker));
    }

    [Fact]
    public async Task FirstSuccessfulCheckBindsAnOlderTabAndNormalGitUpdatesDoNotBreakIt()
    {
        using var fixture = new KnownRepositoryFixture();
        var store = fixture.Repositories;
        var root = fixture.RepositoryPath;
        var saved = await store.RegisterAsync(root);
        Assert.False((await CheckAsync(store, saved.Id)).IsSuccess);
        var metadata = Path.Combine(root, ".git");
        Seed(metadata, metadata);
        Assert.True((await CheckAsync(store, saved.Id)).IsSuccess);
        File.WriteAllText(Path.Combine(metadata, "HEAD.lock"), "ref: refs/heads/new\n");
        File.Move(Path.Combine(metadata, "HEAD.lock"), Path.Combine(metadata, "HEAD"), true);
        File.WriteAllText(Path.Combine(metadata, "index"), "new index");
        Assert.True((await CheckAsync(store, saved.Id)).IsSuccess);
        Directory.Move(metadata, Path.Combine(fixture.RootPath, "old"));
        Seed(metadata, metadata);
        Assert.False((await CheckAsync(store, saved.Id)).IsSuccess);
    }

    [Fact]
    public async Task OfflineTabKeepsItsIdentityAcrossRetryAndReleasesCommitReservation()
    {
        using var fixture = new KnownRepositoryFixture();
        var store = fixture.Repositories;
        var root = fixture.RepositoryPath;
        var metadata = Path.Combine(root, ".git");
        Seed(metadata, metadata);
        var saved = await store.RegisterAsync(root);
        var moved = Path.Combine(fixture.RootPath, "moved");
        Directory.Move(root, moved);
        var calls = 0;
        async Task Commit(ResolveSavedCheckout resolve)
        {
            Assert.Equal(root, (await resolve(default)).WorkTreeDirectory);
            calls++;
        }

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => store.CommitAsync(saved.Id, Commit));
        Assert.Contains("verify", error.Message);
        Assert.Equal(0, calls);
        Assert.False(Directory.Exists(root));
        Assert.Equal(saved, Assert.Single(await store.GetAllAsync()));
        Directory.Move(moved, root);
        await store.CommitAsync(saved.Id, Commit);
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task ADisappearingReconnectTargetCannotClearAnExistingBinding()
    {
        using var fixture = new KnownRepositoryFixture();
        var root = fixture.RepositoryPath;
        var metadata = Path.Combine(root, ".git");
        Seed(metadata, metadata);
        var store = fixture.Repositories;
        var saved = await store.RegisterAsync(root);
        Directory.Move(root, Path.Combine(fixture.RootPath, "moved"));
        var missing = Path.Combine(fixture.RootPath, "gone");
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.ReconnectAsync(saved.Id, root, missing));
        Assert.Contains("verify", error.Message);
        Assert.Null(await store.FindByPathAsync(missing));
        Assert.Equal(saved, await store.FindByPathAsync(root));
        Seed(metadata, metadata);
        Assert.False((await CheckAsync(store, saved.Id)).IsSuccess);
    }

    private static void Seed(string admin, string common)
    {
        Directory.CreateDirectory(admin);
        Directory.CreateDirectory(Path.Combine(common, "objects"));
        File.WriteAllText(Path.Combine(admin, "HEAD"), "ref: refs/heads/main\n");
    }

    private static Task<CommandResponseBase> CheckAsync(KnownGitRepositorysRepository store, Guid id) =>
        new CheckRepositoryAvailabilityCommandResolver(store).Resolve(
            new NativeCommand<CheckRepositoryAvailabilityArguments>
            {
                CommandType = NativeMessageType.CheckRepositoryAvailability,
                CommandUniqueId = "availability",
                Arguments = new CheckRepositoryAvailabilityArguments { KnownRepositoryId = id },
            });
}
