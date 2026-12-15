using ExpressThat.LovelyGit.Services.Git.Cli;
using LovelyGit.Tests.Git;

namespace LovelyGit.Tests.Data;

[Collection(SavedCheckoutCollection.Name)]
public sealed class CheckoutReservationTests
{
    [Fact]
    public async Task CommitReservesOnlyItsOwnFolderUntilItFinishes()
    {
        using var fixture = new KnownRepositoryFixture();
        var store = fixture.Repositories;
        var path = fixture.RepositoryPath;
        InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(path));
        var tab = await store.RegisterAsync(path);
        var other = Path.Combine(fixture.RootPath, "unrelated");
        var attempts = 0;
        var commit = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.CommitAsync(tab.Id, async resolve =>
            {
                Assert.Equal(path, (await resolve(default)).WorkTreeDirectory);
                var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                    store.RemoveWorktreeAsync(path, tab.Id, Delete));
                Assert.Contains("already running", error.Message);
                await Assert.ThrowsAsync<InvalidOperationException>(() => store.RemoveAsync(tab.Id));
                await Assert.ThrowsAsync<InvalidOperationException>(() => store.ReconnectAsync(tab.Id, path, other));
                await Assert.ThrowsAsync<InvalidOperationException>(() => store.CommitAsync(tab.Id, _ => Delete()));
                var unrelated = await store.RegisterAsync(other);
                await store.RemoveAsync(unrelated.Id);
                Assert.Equal(0, attempts);
                Assert.Equal(path, (await store.FindByIdAsync(tab.Id)).Path);
                throw new InvalidOperationException("Hook declined");
            }));
        Assert.Equal("Hook declined", commit.Message);
        var result = await store.RemoveWorktreeAsync(path, tab.Id, Delete);
        Assert.Equal(1, attempts);
        Assert.Equal(tab.Id, result?.Id);
        Assert.Null(await store.TryFindByIdAsync(tab.Id));

        Task Delete()
        {
            attempts++;
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task FailedRemovalReleasesReservationAndKeepsTheTabAndPathIndex()
    {
        using var fixture = new KnownRepositoryFixture();
        var store = fixture.Repositories;
        var path = fixture.RepositoryPath;
        var tab = await store.RegisterAsync(path);
        var committed = false;
        Task Commit(ResolveSavedCheckout _)
        {
            committed = true;
            return Task.CompletedTask;
        }

        var error = await Assert.ThrowsAsync<IOException>(() =>
            store.RemoveWorktreeAsync(path, tab.Id, async () =>
            {
                await Assert.ThrowsAsync<InvalidOperationException>(() => store.CommitAsync(tab.Id, Commit));
                await Assert.ThrowsAsync<InvalidOperationException>(() => store.RemoveAsync(tab.Id));
                await Assert.ThrowsAsync<InvalidOperationException>(() =>
                    store.RemoveWorktreeAsync(path, tab.Id, () => throw new Xunit.Sdk.XunitException("duplicate")));
                throw new IOException("Git rejected removal");
            }));
        Assert.Equal("Git rejected removal", error.Message);
        Assert.False(committed);
        Assert.Equal(tab.Id, (await store.FindByPathAsync(path))?.Id);
        Assert.Equal(tab.Id, Assert.Single(await store.GetAllAsync()).Id);
        await store.CommitAsync(tab.Id, Commit);
        Assert.True(committed);
    }

    [Fact]
    public async Task UnregisteredRemovalPreventsNewTabsAndReconnectionUntilCancellation()
    {
        using var fixture = new KnownRepositoryFixture();
        var store = fixture.Repositories;
        var path = fixture.RepositoryPath;
        var savedPath = Path.Combine(fixture.RootPath, "old");
        var other = await store.RegisterAsync(savedPath);
        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            store.RemoveWorktreeAsync(path, null, async () =>
            {
                await Assert.ThrowsAsync<InvalidOperationException>(() => store.RegisterAsync(path));
                await Assert.ThrowsAsync<InvalidOperationException>(() =>
                    store.ReconnectAsync(other.Id, savedPath, path));
                throw new OperationCanceledException();
            }));
        Assert.Equal(savedPath, (await store.FindByIdAsync(other.Id)).Path);
        Assert.Null(await store.FindByPathAsync(path));
        var saved = await store.RegisterAsync(path);
        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.RemoveWorktreeAsync(path, null, () => throw new Xunit.Sdk.XunitException("wrong tab")));
        Assert.Contains("saved tab", failure.Message);
        Assert.Equal(saved.Id, (await store.FindByPathAsync(path))?.Id);
    }
}
