using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.Submodules;
using ExpressThat.LovelyGit.Services.NativeMessaging;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.WorkingTree;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;
using LovelyGit.Tests.Git;
using LovelyGit.Tests.Git.Submodules;

namespace LovelyGit.Tests.Data;

[Collection(SavedCheckoutCollection.Name)]
public sealed class SubmoduleBoundaryTests
{
    [Fact]
    public async Task BusyChildOrParentCannotBeDeinitializedAndAFailedRetryReleasesBothPaths()
    {
        var root = SubmoduleRepositoryTemplate.CreateCopy("lovelygit-submodule-saved-");
        try
        {
            using var fixture = new KnownRepositoryFixture();
            var store = fixture.Repositories;
            var parent = await store.RegisterAsync(Path.Combine(root.FullName, "parent"));
            var child = await store.RegisterAsync(Path.Combine(root.FullName, "parent", "deps", "library"));
            var file = Path.Combine(child.Path!, "library.txt");
            var bytes = File.ReadAllBytes(file);
            var request = Request(parent.Id);
            request.Arguments!.ExpectedReviewId = await SubmoduleRepositoryTemplate.ReviewAsync(parent.Path!);
            var handler = new ManageSubmoduleCommandResolver(store,
                new SubmoduleCommandService(new GitCliService(), async (arguments, directory, _) =>
                {
                    Assert.Equal(parent.Path, directory);
                    Assert.Equal(["--literal-pathspecs", "submodule", "deinit", "--", "deps/library"], arguments);
                    await Assert.ThrowsAsync<InvalidOperationException>(() => store.RegisterAsync(child.Path!));
                    await Assert.ThrowsAsync<InvalidOperationException>(() => store.RemoveAsync(parent.Id));
                    Assert.Equal(bytes, File.ReadAllBytes(file));
                    Directory.Move(child.Path!, Path.Combine(root.FullName, "deinitialized"));
                    return null;
                }));
            foreach (var id in new[] { child.Id, parent.Id })
            {
                await store.CommitAsync(id, async _ =>
                {
                    var answer = await handler.Resolve(request);
                    Assert.True(File.Exists(file));
                    Assert.Equal(bytes, File.ReadAllBytes(file));
                    AssertFailure(answer, "already running");
                });
            }

            AssertFailure(await handler.Resolve(request), "tab");
            Assert.Equal(bytes, File.ReadAllBytes(file));
            Assert.Equal(2, (await store.GetAllAsync()).Count);
            await store.RemoveAsync(child.Id);
            File.WriteAllText(file, "local work");
            AssertFailure(await handler.Resolve(request), "local");
            Assert.Equal("local work", File.ReadAllText(file));
            File.WriteAllBytes(file, bytes);

            var result = await handler.Resolve(request);
            Assert.True(result.IsSuccess, result.ErrorMessage);
            Assert.False(File.Exists(file));
            Assert.Equal(bytes, File.ReadAllBytes(Path.Combine(root.FullName, "deinitialized", "library.txt")));
            Assert.Equal(parent.Id, Assert.Single(await store.GetAllAsync()).Id);
            await store.RemoveAsync(parent.Id);
            Assert.Empty(await store.GetAllAsync());
        }
        finally
        {
            RepositoryTemplateLifetime.DeleteDirectory(root);
        }
    }

    [Theory]
    [InlineData(false, "reach the saved folder")]
    [InlineData(true, "different checkout")]
    public async Task LostOrReplacedParentReportsAnErrorForReadsAndActions(bool replaced, string expected)
    {
        using var fixture = new KnownRepositoryFixture();
        var store = fixture.Repositories;
        var root = fixture.RepositoryPath;
        InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(root));
        var saved = await store.RegisterAsync(root);
        var offline = Path.Combine(fixture.RootPath, "original");
        Directory.Move(root, offline);
        if (replaced) InitializedRepositoryTemplate.CopyInto(Directory.CreateDirectory(root));
        var get = new GetSubmodulesCommandResolver(store, new NativeSubmoduleReader());
        var read = await get.Resolve(new NativeCommand<GetRemotesCommandArguments>
        {
            CommandType = NativeMessageType.GetSubmodules,
            CommandUniqueId = "refresh",
            Arguments = new GetRemotesCommandArguments { RepositoryId = saved.Id },
        });
        Assert.False(read.IsSuccess);
        Assert.Contains(expected, read.ErrorMessage);
        Assert.Equal("refresh", read.CommandUniqueId);
        Assert.Equal(NativeMessageType.GetSubmodules, read.CommandType);

        var handler = new ManageSubmoduleCommandResolver(store, new SubmoduleCommandService(null!));
        AssertFailure(await handler.Resolve(Request(saved.Id)), expected);
        Assert.Equal(replaced, Directory.Exists(root));
        Assert.False(Directory.Exists(Path.Combine(root, "deps")));
        Assert.False(Directory.Exists(Path.Combine(offline, "deps")));
        Assert.Equal(saved.Id, Assert.Single(await store.GetAllAsync()).Id);
    }

    private static NativeCommand<ManageSubmoduleCommandArguments> Request(Guid id) => new()
    {
        CommandUniqueId = "selected",
        CommandType = NativeMessageType.ManageSubmodule,
        Arguments = new ManageSubmoduleCommandArguments
        {
            RepositoryId = id,
            Path = "deps/library",
            Action = SubmoduleAction.Deinitialize,
        },
    };

    private static void AssertFailure(CommandResponseBase response, string reason)
    {
        Assert.False(response.IsSuccess);
        Assert.Equal(NativeMessageType.ManageSubmodule, response.CommandType);
        Assert.Equal("selected", response.CommandUniqueId);
        Assert.Contains(reason, response.ErrorMessage);
    }
}
