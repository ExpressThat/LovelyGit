using ExpressThat.LovelyGit.Services.Data;
using LovelyGit.Tests.Git;

namespace LovelyGit.Tests.Data;

[Collection(SavedCheckoutCollection.Name)]
public sealed class KnownRepositoryIsolationTests
{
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
