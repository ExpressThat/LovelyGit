using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.NativeMessaging;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.WorkingTree;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;
using LovelyGit.Tests.Data;

namespace LovelyGit.Tests.NativeMessaging;

[Collection(SavedCommandCollection.Name)]
public sealed class RemoteCheckoutTests
{
    [Theory]
    [InlineData("add")]
    [InlineData("rollback")]
    [InlineData("rename")]
    [InlineData("clear push")]
    [InlineData("missing")]
    public async Task LaterStepsCannotWriteIntoAnotherCheckout(string interruption)
    {
        using var fixture = new KnownRepositoryFixture();
        var root = fixture.RepositoryPath;
        var prior = Path.Combine(fixture.RootPath, "prior");
        var replacement = Path.Combine(fixture.RootPath, "replacement");
        if (interruption != "missing") Seed(replacement);
        Seed(root);
        var store = fixture.Repositories;
        var saved = await store.RegisterAsync(root);
        var calls = new List<string>();
        var service = new GitRemoteCommandService(async (folder, args, _) =>
        {
            Assert.Equal(root, folder);
            calls.Add(string.Join(" ", args));
            if (calls.Count == (interruption == "rollback" ? 2 : 1))
            {
                await MoveFixtureAsync(root, prior);
                if (interruption != "missing") await MoveFixtureAsync(replacement, root);
                if (interruption == "rollback") throw new IOException("push URL rejected");
            }
            else if (Directory.Exists(prior))
            {
                File.WriteAllText(Path.Combine(folder, "wrong-checkout"), calls[^1]);
            }
        });
        var command = Edit(saved.Id);
        if (interruption is "rename" or "clear push")
        {
            command.Arguments!.Action = RemoteMutationAction.Update;
            command.Arguments.Name = "origin";
            command.Arguments.NewName = "mirror";
            command.Arguments.PushUrl = null;
            if (interruption == "clear push") command.Arguments.Url = "local.git";
        }

        var response = await new ManageRemoteCommandResolver(store, service).Resolve(command);
        Assert.True(Directory.Exists(prior), response.ErrorMessage);
        Assert.Equal(interruption != "missing", Directory.Exists(root));
        Assert.False(File.Exists(Path.Combine(root, "wrong-checkout")));
        Assert.False(response.IsSuccess);
        Assert.Contains("part", response.ErrorMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(interruption switch
        {
            "rollback" => "push URL rejected",
            "missing" => "saved folder",
            _ => "different checkout",
        }, response.ErrorMessage);
        Assert.Equal(interruption == "rollback" ? 2 : 1, calls.Count);
        Assert.Equal(saved, Assert.Single(await store.GetAllAsync()));
        if (interruption != "missing") await MoveFixtureAsync(root, replacement);
        await MoveFixtureAsync(prior, root);
        Assert.Equal(saved, await store.FindByIdAsync(saved.Id));
        await store.RemoveAsync(saved.Id);
        Assert.Empty(await store.GetAllAsync());
    }

    [Theory]
    [InlineData("fetch")]
    [InlineData("push")]
    [InlineData("pull")]
    [InlineData("edit")]
    public async Task RunningRemoteOperationReservesOnlyItsCheckoutAndAlwaysReleasesIt(string action)
    {
        using var fixture = new KnownRepositoryFixture();
        var root = fixture.RepositoryPath;
        Seed(root);
        var store = fixture.Repositories;
        var saved = await store.RegisterAsync(root);
        var other = Path.Combine(fixture.RootPath, "other");
        Seed(other);
        var tries = 0;
        var writes = 0;
        var service = new GitRemoteCommandService(async (folder, args, token) =>
        {
            Assert.Equal(root, folder);
            if (++tries > 1) return;
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                store.RemoveWorktreeAsync(folder, saved.Id, Write));
            Assert.Contains("already running", error.Message);
            await Assert.ThrowsAsync<InvalidOperationException>(() => store.CommitAsync(saved.Id, _ => Write()));
            await Assert.ThrowsAsync<InvalidOperationException>(() => store.ReconnectAsync(saved.Id, root, other));
            await Assert.ThrowsAsync<InvalidOperationException>(() => store.RemoveAsync(saved.Id));
            var conflict = await new ManageRemoteCommandResolver(store, new GitRemoteCommandService(
                (_, _, _) => Write())).Resolve(Edit(saved.Id));
            Assert.False(conflict.IsSuccess);
            Assert.Contains("already running", conflict.ErrorMessage);
            var unrelated = await store.RegisterAsync(other);
            await store.RemoveAsync(unrelated.Id);
            Assert.Equal(saved, await store.FindByIdAsync(saved.Id));
            throw new IOException("remote unavailable");
        }, (_, _) => Task.FromResult("remote.origin.url\nlocal.git\0"));

        Task<CommandResponseBase> Run()
        {
            if (action == "edit") return new ManageRemoteCommandResolver(store, service).Resolve(Edit(saved.Id));
            GitRemoteCommandResolver resolver = action switch
            {
                "fetch" => new FetchRepositoryCommandResolver(store, service),
                "pull" => new PullRepositoryCommandResolver(store, service),
                _ => new PushRepositoryCommandResolver(store, service),
            };
            return resolver.Resolve(new NativeCommand<GitRemoteCommandArguments>
            {
                CommandUniqueId = "sync",
                CommandType = action switch
                {
                    "fetch" => NativeMessageType.FetchRepository,
                    "pull" => NativeMessageType.PullRepository,
                    _ => NativeMessageType.PushRepository,
                },
                Arguments = new() { RepositoryId = saved.Id },
            });
        }

        var failed = await Run();
        Assert.False(failed.IsSuccess);
        Assert.Equal("remote unavailable", failed.ErrorMessage);
        Assert.Equal(0, writes);
        Assert.Equal(saved, Assert.Single(await store.GetAllAsync()));
        Assert.True((await Run()).IsSuccess);
        Assert.Equal(action == "edit" ? 3 : 2, tries);
        await store.RemoveAsync(saved.Id);
        Assert.Empty(await store.GetAllAsync());

        Task Write()
        {
            writes++;
            return Task.CompletedTask;
        }
    }

    [Theory]
    [InlineData("HEAD")]
    [InlineData("objects")]
    [InlineData("legacy")]
    public async Task IncompleteMetadataBlocksRemoteOperationsUntilRestored(string item)
    {
        using var fixture = new KnownRepositoryFixture();
        var root = fixture.RepositoryPath;
        var store = fixture.Repositories;
        if (item != "legacy") Seed(root);
        var saved = await store.RegisterAsync(root);
        if (item == "HEAD") File.WriteAllText(Path.Combine(root, ".git", "HEAD"), "broken");
        if (item == "objects") Directory.Move(Path.Combine(root, ".git", "objects"), Path.Combine(root, "old"));
        if (item == "legacy") Directory.CreateDirectory(Path.Combine(root, ".git"));
        var writes = 0;
        var resolver = new ManageRemoteCommandResolver(store, new GitRemoteCommandService((_, _, _) =>
        {
            writes++;
            return Task.CompletedTask;
        }));
        var response = await resolver.Resolve(Edit(saved.Id));
        Assert.False(response.IsSuccess);
        Assert.Contains(item == "HEAD" ? "HEAD" : "metadata", response.ErrorMessage);
        Assert.Equal(0, writes);
        Assert.Equal(saved, Assert.Single(await store.GetAllAsync()));
        Seed(root);
        Assert.True((await resolver.Resolve(Edit(saved.Id))).IsSuccess);
        Assert.Equal(2, writes);
    }

    [Fact]
    public async Task MissingIdAndCancelledRemoteDoNotLeaveABusyCheckout()
    {
        using var fixture = new KnownRepositoryFixture();
        var root = fixture.RepositoryPath;
        Seed(root);
        var store = fixture.Repositories;
        var saved = await store.RegisterAsync(root);
        var calls = 0;
        var resolver = new ManageRemoteCommandResolver(store, new GitRemoteCommandService((_, _, _) =>
        {
            calls++;
            throw new OperationCanceledException("operation cancelled");
        }));
        var invalid = await resolver.Resolve(Edit(Guid.Empty));
        Assert.False(invalid.IsSuccess);
        Assert.Equal("RepositoryId is required.", invalid.ErrorMessage);
        var missing = await resolver.Resolve(Edit(Guid.NewGuid()));
        Assert.False(missing.IsSuccess);
        Assert.Contains("saved list", missing.ErrorMessage);
        Assert.Equal(0, calls);
        var cancelled = await resolver.Resolve(Edit(saved.Id));
        Assert.False(cancelled.IsSuccess);
        Assert.Equal("operation cancelled", cancelled.ErrorMessage);
        Assert.Equal(1, calls);
        Assert.Equal(saved, Assert.Single(await store.GetAllAsync()));
        await store.RemoveAsync(saved.Id);
        Assert.Empty(await store.GetAllAsync());
    }

    private static async Task MoveFixtureAsync(string source, string destination)
    {
        // Retry only the fixture rename if Windows temporarily denies the move.
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                Directory.Move(source, destination);
                return;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException &&
                OperatingSystem.IsWindows() && attempt < 3 &&
                (error.HResult & 0xffff) is 5 or 32 && Directory.Exists(source) && !Path.Exists(destination))
            {
                await Task.Delay(10 << attempt);
            }
        }
    }

    private static void Seed(string path)
    {
        var git = Path.Combine(path, ".git");
        Directory.CreateDirectory(Path.Combine(git, "objects"));
        File.WriteAllText(Path.Combine(git, "HEAD"), "ref: refs/heads/main\n");
        File.WriteAllText(Path.Combine(git, "config"), "[remote \"origin\"]\nurl = local.git\npushurl = push.git\n");
    }

    private static NativeCommand<ManageRemoteCommandArguments> Edit(Guid id) => new()
    {
        CommandUniqueId = "edit",
        CommandType = NativeMessageType.ManageRemote,
        Arguments = new()
        {
            RepositoryId = id,
            Action = RemoteMutationAction.Add,
            Name = "mirror",
            Url = "new.git",
            PushUrl = "new-push.git",
        },
    };
}
