using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.Lfs;
using ExpressThat.LovelyGit.Services.NativeMessaging;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.Lfs;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;
using LovelyGit.Tests.Data;
using LovelyGit.Tests.Git;

namespace LovelyGit.Tests.NativeMessaging;

[Collection(SavedCommandCollection.Name)]
public sealed class LfsCheckoutTests
{
    private readonly NativeGitLfsStateReader _reader = new(new GitCliService());

    [Theory]
    [InlineData("empty", "required")]
    [InlineData("removed", "saved list")]
    [InlineData("missing", "saved folder")]
    [InlineData("legacy", "metadata")]
    [InlineData("replaced", "different checkout")]
    [InlineData("broken", "HEAD")]
    public async Task InvalidTabCannotReadOrRunLfs(string problem, string message)
    {
        using var fixture = new KnownRepositoryFixture();
        var root = fixture.RepositoryPath;
        var store = fixture.Repositories;
        if (problem != "legacy") Seed(root);
        var saved = await store.RegisterAsync(root);
        var id = problem == "empty" ? Guid.Empty : saved.Id;
        if (problem == "removed") await store.RemoveAsync(id);
        if (problem == "legacy") Directory.CreateDirectory(Path.Combine(root, ".git"));
        if (problem == "broken") File.WriteAllText(Path.Combine(root, ".git", "HEAD"), "invalid");
        if (problem is "missing" or "replaced")
        {
            Directory.Move(root, Path.Combine(fixture.RootPath, "prior"));
            if (problem == "replaced") Seed(root);
        }

        var calls = 0;
        var manage = Manager(fixture, (path, _, _) =>
        {
            calls++;
            File.WriteAllText(Path.Combine(path, ".gitattributes"), "unexpected");
            return Done();
        });
        AssertFailure(await ReadAsync(fixture, id), message, NativeMessageType.GetGitLfsState);
        AssertFailure(await manage.Resolve(Edit(id)), message);
        Assert.Equal(0, calls);
        Assert.False(File.Exists(Path.Combine(root, ".gitattributes")));
        Assert.Equal(problem != "missing", Directory.Exists(root));
        Assert.Equal(problem == "removed" ? 0 : 1, (await store.GetAllAsync()).Count);
    }

    [Theory]
    [InlineData(GitLfsAction.Install)]
    [InlineData(GitLfsAction.Track)]
    [InlineData(GitLfsAction.Untrack)]
    [InlineData(GitLfsAction.Fetch)]
    [InlineData(GitLfsAction.Pull)]
    [InlineData(GitLfsAction.Prune)]
    public async Task BusyCheckoutRejectsWritesButAllowsStatus(GitLfsAction action)
    {
        using var fixture = new KnownRepositoryFixture();
        var root = fixture.RepositoryPath;
        Seed(root);
        var store = fixture.Repositories;
        var saved = await store.RegisterAsync(root);
        var calls = 0;
        var manage = Manager(fixture, (_, _, _) =>
        {
            calls++;
            return Done();
        });
        await store.WithVerifiedCheckoutAsync(saved.Id, async _ =>
        {
            AssertFailure(await manage.Resolve(Edit(saved.Id, action)), "already running");
            var read = await ReadAsync(fixture, saved.Id);
            Assert.True(read.IsSuccess, read.ErrorMessage);
            Assert.Empty(Assert.IsType<CommandResponse<LfsRepositoryState>>(read).Result!.TrackedPatterns);
        });
        Assert.Equal(0, calls);
        Assert.False(File.Exists(Path.Combine(root, ".gitattributes")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NeverReturnAnotherCheckoutAfterGitRan(bool replace)
    {
        using var fixture = new KnownRepositoryFixture();
        var root = fixture.RepositoryPath;
        var prior = Path.Combine(fixture.RootPath, "prior");
        Seed(root);
        var saved = await fixture.Repositories.RegisterAsync(root);
        var calls = 0;
        var manage = Manager(fixture, (path, args, _) =>
        {
            calls++;
            Assert.Equal(root, path);
            Assert.Equal(["lfs", "track", "--", "*.asset"], args);
            File.WriteAllText(Path.Combine(root, ".gitattributes"), "*.asset filter=lfs\n");
            Directory.Move(root, prior);
            if (replace)
            {
                Seed(root);
                File.WriteAllText(Path.Combine(root, ".gitattributes"), "*.asset filter=lfs\nother filter=lfs\n");
            }
            return Done();
        });
        var response = await manage.Resolve(Edit(saved.Id));
        AssertFailure(response, "may have changed");
        Assert.Contains(replace ? "different checkout" : "saved folder", response.ErrorMessage);
        Assert.Equal(1, calls);
        Assert.Equal("*.asset filter=lfs\n", File.ReadAllText(Path.Combine(prior, ".gitattributes")));
        if (replace) Directory.Move(root, Path.Combine(fixture.RootPath, "other"));
        Directory.Move(prior, root);
        var current = await ReadAsync(fixture, saved.Id);
        Assert.Equal(["*.asset"], Assert.IsType<CommandResponse<LfsRepositoryState>>(current).Result!.TrackedPatterns);
        await fixture.Repositories.RemoveAsync(saved.Id);
        Assert.Empty(await fixture.Repositories.GetAllAsync());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RunningEditReservesJustItsCheckoutAndAllowsRetry(bool cancel)
    {
        using var fixture = new KnownRepositoryFixture();
        var store = fixture.Repositories;
        var root = fixture.RepositoryPath;
        var other = Path.Combine(fixture.RootPath, "other");
        Seed(root);
        Seed(other);
        var saved = await store.RegisterAsync(root);
        var attributes = Path.Combine(root, ".gitattributes");
        var calls = 0;
        var manage = Manager(fixture, async (path, _, token) =>
        {
            Assert.Equal(root, path);
            if (++calls > 1)
            {
                File.WriteAllText(attributes, "*.asset filter=lfs\n");
                return (0, "", "");
            }
            var busy = await Assert.ThrowsAsync<InvalidOperationException>(() => store.RemoveAsync(saved.Id));
            Assert.Contains("already running", busy.Message);
            await Assert.ThrowsAsync<InvalidOperationException>(() => store.ReconnectAsync(saved.Id, root, other));
            var second = await store.RegisterAsync(other);
            await store.RemoveAsync(second.Id);
            if (cancel) throw new OperationCanceledException("Git LFS cancelled", token);
            return (1, "", "pattern rejected");
        });
        AssertFailure(await manage.Resolve(Edit(saved.Id)), cancel ? "cancelled" : "pattern rejected");
        Assert.False(File.Exists(attributes));
        Assert.Equal(saved, Assert.Single(await store.GetAllAsync()));
        var retry = await manage.Resolve(Edit(saved.Id));
        Assert.True(retry.IsSuccess, retry.ErrorMessage);
        Assert.Equal(["*.asset"], Assert.IsType<CommandResponse<LfsRepositoryState>>(retry).Result!.TrackedPatterns);
        Assert.Equal(2, calls);
        Assert.Equal("*.asset filter=lfs\n", File.ReadAllText(attributes));
        Assert.False(File.Exists(Path.Combine(other, ".gitattributes")));
        await store.RemoveAsync(saved.Id);
        Assert.Empty(await store.GetAllAsync());
    }

    private static void Seed(string path) => InitializedRepositoryTemplate.CopyInto(Directory.CreateDirectory(path));

    private static Task<(int, string, string)> Done() => Task.FromResult((0, "", ""));

    private ManageGitLfsCommandResolver Manager(KnownRepositoryFixture fixture, GitLfsCommandService.RunGit run) =>
        new(fixture.Repositories, new GitLfsCommandService(run, _reader));

    private Task<CommandResponseBase> ReadAsync(KnownRepositoryFixture fixture, Guid id) =>
        new GetGitLfsStateCommandResolver(fixture.Repositories, _reader).Resolve(
            new NativeCommand<GetGitLfsStateCommandArguments>
            {
                CommandUniqueId = "lfs",
                CommandType = NativeMessageType.GetGitLfsState,
                Arguments = new() { RepositoryId = id },
            });

    private static NativeCommand<ManageGitLfsCommandArguments> Edit(Guid id, GitLfsAction action = GitLfsAction.Track) =>
        new()
        {
            CommandUniqueId = "lfs",
            CommandType = NativeMessageType.ManageGitLfs,
            Arguments = new() { RepositoryId = id, Action = action, Pattern = "*.asset" },
        };

    private static void AssertFailure(
        CommandResponseBase response, string text, NativeMessageType type = NativeMessageType.ManageGitLfs)
    {
        Assert.False(response.IsSuccess);
        Assert.Equal(type, response.CommandType);
        Assert.Equal("lfs", response.CommandUniqueId);
        Assert.Contains(text, response.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }
}
