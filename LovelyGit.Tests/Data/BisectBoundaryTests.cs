using ExpressThat.LovelyGit.Services.Git.Bisect;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.NativeMessaging;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.Bisect;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;
using LovelyGit.Tests.Git.Bisect;

namespace LovelyGit.Tests.Data;

[Collection(SavedCheckoutCollection.Name)]
public sealed class BisectBoundaryTests
{
    [Fact]
    public async Task OtherEditsBlockStartAndResetButNotReadingTheSession()
    {
        using var fixture = new KnownRepositoryFixture();
        var root = fixture.RepositoryPath;
        var history = BisectRepository.CopyInto(root);
        var store = fixture.Repositories;
        var saved = await store.RegisterAsync(root);
        var handler = Handler(fixture);
        var request = Request(saved.Id, history[0]);
        var git = Path.Combine(root, ".git");
        var head = Path.Combine(git, "HEAD");
        var file = Path.Combine(root, "behavior.txt");
        var start = Path.Combine(git, "BISECT_START");
        var index = File.ReadAllBytes(Path.Combine(git, "index"));

        await store.CommitAsync(saved.Id, async _ =>
        {
            AssertFailure(await handler.Resolve(request), "already running");
            Assert.False(File.Exists(start));
            Assert.Equal("ref: refs/heads/main", File.ReadAllText(head).Trim());
            Assert.Equal(index, File.ReadAllBytes(Path.Combine(git, "index")));
            Assert.Equal("bad revision 4\n", File.ReadAllText(file));
        });

        var started = await handler.Resolve(request);
        Assert.True(started.IsSuccess, started.ErrorMessage);
        var state = Assert.IsType<CommandResponse<GitBisectState>>(started).Result!;
        Assert.True(state.IsActive);
        var candidate = File.ReadAllText(head);
        var contents = File.ReadAllText(file);
        request.Arguments!.Action = GitBisectAction.Reset;
        request.Arguments.ExpectedStateId = state.StateId;
        await store.CommitAsync(saved.Id, async _ =>
        {
            var read = await ReadAsync(fixture, saved.Id);
            Assert.Equal(state.StateId, Assert.IsType<CommandResponse<GitBisectState>>(read).Result!.StateId);
            AssertFailure(await handler.Resolve(request), "already running");
            Assert.True(File.Exists(start));
            Assert.Equal(candidate, File.ReadAllText(head));
            Assert.Equal(contents, File.ReadAllText(file));
        });

        var reset = await handler.Resolve(request);
        Assert.True(reset.IsSuccess, reset.ErrorMessage);
        Assert.False(File.Exists(start));
        Assert.Equal("ref: refs/heads/main", File.ReadAllText(head).Trim());
        Assert.Equal("bad revision 4\n", File.ReadAllText(file));
        await store.RemoveAsync(saved.Id);
        Assert.Empty(await store.GetAllAsync());
    }

    [Theory]
    [InlineData(false, "reach the saved folder")]
    [InlineData(true, "different checkout")]
    public async Task MissingOrReplacedSourceCannotReadOrStart(bool replace, string expected)
    {
        using var fixture = new KnownRepositoryFixture();
        var root = fixture.RepositoryPath;
        var history = BisectRepository.CopyInto(root);
        var store = fixture.Repositories;
        var saved = await store.RegisterAsync(root);
        var away = Path.Combine(fixture.RootPath, "away");
        Directory.Move(root, away);
        if (replace) BisectRepository.CopyInto(Directory.CreateDirectory(root).FullName);
        var original = File.ReadAllBytes(Path.Combine(away, ".git", "index"));
        var read = await ReadAsync(fixture, saved.Id);
        Assert.False(read.IsSuccess);
        Assert.Equal("read", read.CommandUniqueId);
        Assert.Equal(NativeMessageType.GetBisectState, read.CommandType);
        Assert.Contains(expected, read.ErrorMessage);
        AssertFailure(await Handler(fixture).Resolve(Request(saved.Id, history[0])), expected);
        Assert.Equal(replace, Directory.Exists(root));
        Assert.False(File.Exists(Path.Combine(root, ".git", "BISECT_START")));
        Assert.False(File.Exists(Path.Combine(away, ".git", "BISECT_START")));
        Assert.Equal(original, File.ReadAllBytes(Path.Combine(away, ".git", "index")));
        if (replace)
        {
            Assert.Equal("ref: refs/heads/main", File.ReadAllText(Path.Combine(root, ".git", "HEAD")).Trim());
            Directory.Move(root, Path.Combine(fixture.RootPath, "replacement"));
        }
        Directory.Move(away, root);
        Assert.True((await ReadAsync(fixture, saved.Id)).IsSuccess);
        await store.RemoveAsync(saved.Id);
    }

    [Fact]
    public async Task BlockedCheckoutLeavesUncommittedEditsAndReleasesTheSavedTabForRetry()
    {
        using var fixture = new KnownRepositoryFixture();
        var root = fixture.RepositoryPath;
        var history = BisectRepository.CopyInto(root);
        var saved = await fixture.Repositories.RegisterAsync(root);
        var handler = Handler(fixture);
        var request = Request(saved.Id, history[0]);
        var path = Path.Combine(root, "behavior.txt");
        var original = File.ReadAllBytes(path);
        File.WriteAllText(path, "local notes");
        var git = Path.Combine(root, ".git");

        var blocked = await handler.Resolve(request);

        AssertFailure(blocked, "bisect");
        Assert.Equal("local notes", File.ReadAllText(path));
        Assert.Equal("ref: refs/heads/main", File.ReadAllText(Path.Combine(git, "HEAD")).Trim());
        Assert.Equal(history[^1], File.ReadAllText(Path.Combine(git, "refs", "heads", "main")).Trim());
        Assert.False(File.Exists(Path.Combine(git, "BISECT_START")));
        Assert.Equal(saved.Id, Assert.Single(await fixture.Repositories.GetAllAsync()).Id);

        File.WriteAllBytes(path, original);
        var retried = await handler.Resolve(request);
        Assert.True(retried.IsSuccess, retried.ErrorMessage);
        var state = Assert.IsType<CommandResponse<GitBisectState>>(retried).Result!;
        Assert.True(state.IsActive);
        Assert.Equal(state.CurrentCommit, File.ReadAllText(Path.Combine(git, "HEAD")).Trim());
        Assert.NotEqual(history[^1], state.CurrentCommit);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RejectedActionsLeaveTheCheckoutAndSessionUntouched(bool active)
    {
        using var fixture = new KnownRepositoryFixture();
        var root = fixture.RepositoryPath;
        var history = BisectRepository.CopyInto(root);
        var saved = await fixture.Repositories.RegisterAsync(root);
        var git = Path.Combine(root, ".git");
        var start = Path.Combine(git, "BISECT_START");
        var log = Path.Combine(git, "BISECT_LOG");
        var index = File.ReadAllBytes(Path.Combine(git, "index"));
        if (active) File.WriteAllText(start, "main\n");
        var state = Assert.IsType<CommandResponse<GitBisectState>>(await ReadAsync(fixture, saved.Id)).Result!;
        Assert.Equal(active, state.IsActive);
        var request = Request(saved.Id, history[0]);
        request.Arguments!.Action = active ? (GitBisectAction)999 : GitBisectAction.Reset;
        request.Arguments.ExpectedStateId = state.StateId ?? "previous-session";

        var response = await Handler(fixture).Resolve(request);

        AssertFailure(response, active ? "action" : "No bisect session");
        Assert.Equal(active ? "main\n" : null, File.Exists(start) ? File.ReadAllText(start) : null);
        Assert.False(File.Exists(log));
        Assert.Equal(index, File.ReadAllBytes(Path.Combine(git, "index")));
        Assert.Equal("ref: refs/heads/main", File.ReadAllText(Path.Combine(git, "HEAD")).Trim());
        Assert.Equal("bad revision 4\n", File.ReadAllText(Path.Combine(root, "behavior.txt")));
        await fixture.Repositories.RemoveAsync(saved.Id);
        Assert.Empty(await fixture.Repositories.GetAllAsync());
    }

    private static ManageBisectCommandResolver Handler(KnownRepositoryFixture fixture) =>
        new(fixture.Repositories, new GitBisectCommandService(
            new GitOperationService(new GitCliService()), new NativeGitBisectStateReader()));

    private static Task<CommandResponseBase> ReadAsync(KnownRepositoryFixture fixture, Guid id) =>
        new GetBisectStateCommandResolver(fixture.Repositories, new NativeGitBisectStateReader())
            .Resolve(new NativeCommand<GetBisectStateCommandArguments>
            {
                CommandUniqueId = "read",
                CommandType = NativeMessageType.GetBisectState,
                Arguments = new GetBisectStateCommandArguments { RepositoryId = id },
            });

    private static NativeCommand<ManageBisectCommandArguments> Request(Guid id, string good) => new()
    {
        CommandType = NativeMessageType.ManageBisect,
        CommandUniqueId = "change",
        Arguments = new ManageBisectCommandArguments
        {
            RepositoryId = id,
            Action = GitBisectAction.Start,
            GoodCommit = good,
        },
    };

    private static void AssertFailure(CommandResponseBase result, string message)
    {
        Assert.False(result.IsSuccess);
        Assert.Equal("change", result.CommandUniqueId);
        Assert.Equal(NativeMessageType.ManageBisect, result.CommandType);
        Assert.Contains(message, result.ErrorMessage);
    }
}
