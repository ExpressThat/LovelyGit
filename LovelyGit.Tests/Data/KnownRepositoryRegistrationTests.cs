using ExpressThat.LovelyGit.Services.Data.Models;
using ExpressThat.LovelyGit.Services.Data.Repositorys;

namespace LovelyGit.Tests.Data;

[Collection(PerformanceTestCollection.Name)]
public sealed class KnownRepositoryRegistrationTests
{
    [Fact]
    public async Task RecreatingAMissingFolderReusesItsTabAndPosition()
    {
        using var fixture = new KnownRepositoryFixture();
        var repositories = fixture.Repositories;
        var saved = await repositories.AddAsync(Entry(fixture.RepositoryPath, "Saved name"));
        var other = await repositories.AddAsync(Entry(fixture.RootPath, "Workspace"));
        Directory.Delete(fixture.RepositoryPath);
        Directory.CreateDirectory(fixture.RepositoryPath);

        var reopened = await repositories.AddAsync(Entry(
            fixture.RepositoryPath + Path.DirectorySeparatorChar, "New checkout"));

        Assert.Equal(saved, reopened);
        Assert.Equal(saved, await repositories.FindByPathAsync(fixture.RepositoryPath));
        Assert.Equal(saved, await repositories.RegisterAsync(fixture.RepositoryPath));
        Assert.Equal(new[] { saved, other }, await repositories.GetAllAsync());
        var order = new KnownGitRepositoryOrderRepository(fixture.Context);
        Assert.Equal(new[] { saved.Id, other.Id }, await order.GetOrderAsync());
    }

    [Fact]
    public async Task ConcurrentOpensOfTheSameFolderShareOneRecordAndOneOrderEntry()
    {
        using var fixture = new KnownRepositoryFixture();
        var repositories = fixture.Repositories;
        var tasks = Enumerable.Range(0, 12).Select(index =>
            index % 2 == 0
                ? repositories.RegisterAsync(fixture.RepositoryPath)
                : repositories.AddAsync(Entry(fixture.RepositoryPath, $"Tab {index}")));
        var opened = await Task.WhenAll(tasks);

        var single = Assert.Single(await repositories.GetAllAsync());
        Assert.All(opened, entry => Assert.Equal(single, entry));
        Assert.Equal(single, await repositories.FindByPathAsync(fixture.RepositoryPath));
        var order = new KnownGitRepositoryOrderRepository(fixture.Context);
        Assert.Equal(single.Id, Assert.Single(await order.GetOrderAsync()));
    }

    [Fact]
    public async Task InvalidRegistrationLeavesIndexAndOrderIntactAndDoesNotBlockRetry()
    {
        using var fixture = new KnownRepositoryFixture();
        var repositories = fixture.Repositories;
        var saved = await repositories.AddAsync(Entry(fixture.RepositoryPath, "Saved"));
        var error = await Assert.ThrowsAnyAsync<ArgumentException>(() =>
            repositories.AddAsync(Entry(" ", "Broken")));

        Assert.Contains("path", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(saved, Assert.Single(await repositories.GetAllAsync()));
        Assert.Equal(saved, await repositories.FindByPathAsync(fixture.RepositoryPath));
        var order = new KnownGitRepositoryOrderRepository(fixture.Context);
        Assert.Equal(saved.Id, Assert.Single(await order.GetOrderAsync()));

        await repositories.RemoveAsync(saved.Id);
        Assert.Empty(await order.GetOrderAsync());
        var fresh = await repositories.RegisterAsync(fixture.RepositoryPath);
        Assert.NotEqual(saved.Id, fresh.Id);
        Assert.Equal("Repository", fresh.Name);
        Assert.Equal(fixture.RepositoryPath, fresh.Path);
        Assert.Equal(fresh, Assert.Single(await repositories.GetAllAsync()));
        Assert.Equal(fresh.Id, Assert.Single(await order.GetOrderAsync()));
    }

    private static KnownGitRepository Entry(string path, string name) =>
        new() { Id = Guid.NewGuid(), Name = name, Path = path };
}
