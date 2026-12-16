using ExpressThat.LovelyGit.Services.Data;
using LovelyGit.Tests.Git;

namespace LovelyGit.Tests.Data;

[Collection(SavedCheckoutCollection.Name)]
public sealed class KnownRepositoryIsolationTests
{
    [Fact]
    public async Task ConcurrentStoresCanIndependentlyRegisterAndForgetTheSamePath()
    {
        using var first = new KnownRepositoryFixture();
        using var second = new KnownRepositoryFixture();
        var path = first.RepositoryPath;
        var saved = await Task.WhenAll(
            first.Repositories.RegisterAsync(path),
            second.Repositories.RegisterAsync(path));
        Assert.NotEqual(saved[0].Id, saved[1].Id);

        var extra = second.Repositories.RegisterAsync(second.RepositoryPath);
        await Task.WhenAll(first.Repositories.RemoveAsync(saved[0].Id), extra);
        first.Reopen();
        second.Reopen();
        Assert.Empty(await first.Repositories.GetAllAsync());
        Assert.Null(await first.Repositories.FindByPathAsync(path));
        Assert.Equal(saved[1], await second.Repositories.FindByPathAsync(path));
        Assert.Equal(new[] { saved[1], await extra }, await second.Repositories.GetAllAsync());
    }

    [Fact]
    public async Task ReopeningOneStoreWhileAnotherIsOpenKeepsTabsAndEnvironmentSeparate()
    {
        var variable = LovelyGitDataDirectory.OverrideEnvironmentVariable;
        var original = Environment.GetEnvironmentVariable(variable);
        using var first = new KnownRepositoryFixture();
        using var second = new KnownRepositoryFixture();
        InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(first.RepositoryPath));
        InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(second.RepositoryPath));
        var left = await first.Repositories.RegisterAsync(first.RepositoryPath);
        var right = await second.Repositories.RegisterAsync(second.RepositoryPath);

        first.Reopen();
        Assert.Equal(left, Assert.Single(await first.Repositories.GetAllAsync()));
        Assert.Equal(right, Assert.Single(await second.Repositories.GetAllAsync()));
        Assert.Equal(original, Environment.GetEnvironmentVariable(variable));
        await first.Repositories.RemoveAsync(left.Id);

        second.Reopen();
        Assert.Equal(right, Assert.Single(await second.Repositories.GetAllAsync()));
        Assert.Empty(await first.Repositories.GetAllAsync());
    }
}
