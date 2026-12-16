using BLite.Core.Transactions;
using ExpressThat.LovelyGit.Services.Data;
using ExpressThat.LovelyGit.Services.Data.Models;
using ExpressThat.LovelyGit.Services.Data.Repositorys;

namespace LovelyGit.Tests.Data;

[Collection(SavedCheckoutCollection.Name)]
public sealed class RepositoryOrderTransactionTests
{
    [Fact]
    public async Task RemovingATabClearsAllItsLegacyEntriesAndKeepsTheOtherTabsInOrder()
    {
        using var fixture = new KnownRepositoryFixture();
        var store = fixture.Repositories;
        var first = await store.RegisterAsync(fixture.RootPath);
        var middle = await store.RegisterAsync(fixture.RepositoryPath);
        var last = await store.RegisterAsync(Path.Combine(fixture.RootPath, "Offline"));
        var context = fixture.Context;
        using (var transaction = context.BeginTransaction())
        {
            using var retention = BLiteTransactionRetention.Track(transaction);
            await context.KnownGitRepositoryOrders.UpdateAsync(new KnownGitRepositoryOrder
            {
                Id = "default",
                RepositoryIds = [last.Id, middle.Id, first.Id, middle.Id, last.Id],
            }, transaction);
            await context.SaveChangesAsync(transaction);
        }

        Assert.Equal(new[] { last, middle, first }, await store.GetAllAsync());
        await store.RemoveAsync(middle.Id);
        fixture.Reopen();
        await CheckState(fixture, [last, first]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FailedOrderWriteCannotLeaveAnUnorderedTab(bool existing)
    {
        using var fixture = new KnownRepositoryFixture();
        var order = new FaultingOrder(fixture.Context);
        var store = new KnownGitRepositorysRepository(fixture.Context, order);
        KnownGitRepository[] before = existing ? [await store.RegisterAsync(fixture.RootPath)] : [];
        order.Fail = true;
        var error = await Assert.ThrowsAsync<IOException>(() => store.RegisterAsync(fixture.RepositoryPath));
        Assert.Equal("Order write interrupted", error.Message);
        await CheckState(fixture, before);
        fixture.Reopen();
        await CheckState(fixture, before);

        var fresh = await fixture.Repositories.RegisterAsync(fixture.RepositoryPath);
        fixture.Reopen();
        await CheckState(fixture, [.. before, fresh]);
    }

    [Fact]
    public async Task FailedRemovalOfUnavailableCheckoutPreservesOrderAndIndexForRetry()
    {
        using var fixture = new KnownRepositoryFixture();
        var order = new FaultingOrder(fixture.Context);
        var store = new KnownGitRepositorysRepository(fixture.Context, order);
        var first = await store.RegisterAsync(fixture.RepositoryPath);
        var second = await store.RegisterAsync(fixture.RootPath);
        Directory.Delete(fixture.RepositoryPath);
        order.Fail = true;
        var error = await Assert.ThrowsAsync<IOException>(() => store.RemoveAsync(first.Id));
        Assert.Equal("Order write interrupted", error.Message);
        await CheckState(fixture, [first, second]);
        fixture.Reopen();
        await CheckState(fixture, [first, second]);

        await fixture.Repositories.RemoveAsync(first.Id);
        fixture.Reopen();
        await CheckState(fixture, [second]);
        Assert.False(Directory.Exists(fixture.RepositoryPath));
    }

    private static async Task CheckState(KnownRepositoryFixture fixture, KnownGitRepository[] expected)
    {
        var order = new KnownGitRepositoryOrderRepository(fixture.Context);
        var key = OperatingSystem.IsWindows() ? fixture.RepositoryPath.ToUpperInvariant() : fixture.RepositoryPath;
        var tab = expected.SingleOrDefault(item => item.Path == fixture.RepositoryPath);
        Assert.Equal(expected, await fixture.Repositories.GetAllAsync());
        Assert.Equal(expected.Select(item => item.Id), await order.GetOrderAsync());
        Assert.Equal(tab?.Id, (await fixture.Context.KnownGitRepositoryPaths.FindByIdAsync(key))?.RepositoryId);
        Assert.Equal(tab, await fixture.Repositories.FindByPathAsync(fixture.RepositoryPath));
    }

    private sealed class FaultingOrder(AppDbContext context) : KnownGitRepositoryOrderRepository(context)
    {
        public bool Fail { get; set; }

        internal override async Task WriteOrderAsync(
            KnownGitRepositoryOrder model, bool exists, ITransaction transaction)
        {
            await base.WriteOrderAsync(model, exists, transaction);
            if (Fail) throw new IOException("Order write interrupted");
        }
    }
}
