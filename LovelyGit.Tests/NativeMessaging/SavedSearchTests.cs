using ExpressThat.LovelyGit.Services.Git.CommitSearch;
using ExpressThat.LovelyGit.Services.NativeMessaging;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.CommitGraph;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;
using LovelyGit.Tests.Data;
using LovelyGit.Tests.Git;
using LovelyGit.Tests.Git.Branches;
using LovelyGit.Tests.Git.CommitSearch;

namespace LovelyGit.Tests.NativeMessaging;

[Collection(SavedCommandCollection.Name)]
public sealed class SavedSearchTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DeepSearchDropsTheFrontierWhenTheSavedCheckoutDisappearsOrIsReplaced(bool replace)
    {
        using var fixture = new KnownRepositoryFixture();
        using var service = new CommitSearchService();
        var history = CommitSearchServiceSessionTests.CopyHistory("lovelygit-saved-search-");
        try
        {
            var root = Path.Combine(fixture.RootPath, "selected");
            var away = Path.Combine(fixture.RootPath, "away");
            Directory.Move(history.FullName, root);
            var saved = await fixture.Repositories.RegisterAsync(root);
            var arguments = new SearchCommitsCommandArguments
            {
                KnownRepositoryId = saved.Id,
                Query = " newest session needle ",
            };
            var first = Assert.IsType<CommandResponse<CommitSearchResponse>>(await Search(fixture, service, arguments));
            Assert.True(first.Result!.IsPartial);
            var match = Assert.Single(first.Result.Results);
            Assert.Equal(1, service.RetainedSessionCount);

            var packs = Path.Combine(root, ".git", "objects", "pack");
            foreach (var extension in new[] { "*.pack", "*.idx" })
            {
                var file = Assert.Single(Directory.EnumerateFiles(packs, extension));
                using var exclusive = File.Open(file, FileMode.Open, FileAccess.Read, FileShare.None);
                Assert.True(exclusive.Length > 0);
            }
            Directory.Move(root, away);
            if (replace) InitializedRepositoryTemplate.CopyInto(Directory.CreateDirectory(root));
            arguments.Deep = true;
            var failed = await Search(fixture, service, arguments);
            AssertFailure(failed, replace ? "different checkout" : "saved folder");
            Assert.Equal(0, service.RetainedSessionCount);
            Assert.False(service.ExpirationScheduled);
            Assert.Equal(replace, Directory.Exists(root));

            if (replace) Directory.Move(root, Path.Combine(fixture.RootPath, "replacement"));
            Directory.Move(away, root);
            var retry = Assert.IsType<CommandResponse<CommitSearchResponse>>(await Search(fixture, service, arguments));
            Assert.True(retry.IsSuccess);
            Assert.False(retry.Result!.IsPartial);
            Assert.Equal(match.Hash, Assert.Single(retry.Result.Results).Hash);

            await fixture.Repositories.RemoveAsync(saved.Id);
            AssertFailure(await Search(fixture, service, arguments), "no longer in your saved list");
            Assert.True(Directory.Exists(root));
        }
        finally
        {
            if (Directory.Exists(history.FullName)) TemporaryGitDirectory.Delete(history);
        }
    }

    [Fact]
    public async Task NullFiltersAreRejectedBeforeDiscovery()
    {
        using var fixture = new KnownRepositoryFixture();
        using var service = new CommitSearchService();
        var valid = new SearchCommitsCommandArguments { KnownRepositoryId = Guid.NewGuid(), Query = "needle" };
        foreach (var malformed in new[]
        {
            valid with { Query = null! },
            valid with { Author = null! },
            valid with { Scope = null! },
        })
        {
            AssertFailure(await Search(fixture, service, malformed), "cannot be null");
        }
        Assert.Equal(0, service.RetainedSessionCount);
        Assert.Empty(Directory.EnumerateFileSystemEntries(fixture.RepositoryPath));
    }

    private static void AssertFailure(CommandResponseBase response, string message)
    {
        Assert.False(response.IsSuccess);
        Assert.Equal("search", response.CommandUniqueId);
        Assert.Equal(NativeMessageType.SearchCommits, response.CommandType);
        Assert.Contains(message, response.ErrorMessage);
    }

    private static Task<CommandResponseBase> Search(KnownRepositoryFixture fixture, CommitSearchService service,
        SearchCommitsCommandArguments arguments) =>
        new SearchCommitsCommandResolver(fixture.Repositories, service).Resolve(
            new NativeCommand<SearchCommitsCommandArguments>
            {
                CommandUniqueId = "search",
                CommandType = NativeMessageType.SearchCommits,
                Arguments = arguments,
            });
}
