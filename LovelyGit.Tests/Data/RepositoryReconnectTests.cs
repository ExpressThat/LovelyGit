using System.Text.Json.Serialization.Metadata;
using ExpressThat.LovelyGit.Services.Data.Models;
using ExpressThat.LovelyGit.Services.Data.Repositorys;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using ExpressThat.LovelyGit.Services.NativeMessaging;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.KnownRepository;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;
using ExpressThat.LovelyGit.Services.Settings;

namespace LovelyGit.Tests.Data;

[Collection(PerformanceTestCollection.Name)]
public sealed class RepositoryReconnectTests
{
    [Fact]
    public async Task ReconnectPreservesSelectionAndOrderAndWatchesTheNewFolder()
    {
        using var fixture = new KnownRepositoryFixture();
        var repositories = fixture.Repositories;
        var saved = await repositories.RegisterAsync(fixture.RepositoryPath);
        var other = await repositories.RegisterAsync(fixture.RootPath);
        var settings = new SettingsManager(fixture.Context);
        await settings.SetSetting<Guid?>(SettingsResolver.CurrentGitRepositoryId, saved.Id);
        var path = CreateRoot(fixture, "Moved folder");
        var messaging = new Changes();
        using var watcher = new WorkingTreeWatcherService(messaging, repositories);
        var resolver = new ReconnectRepositoryCommandResolver(repositories, settings, watcher);

        var response = await resolver.Resolve(Command(saved, path + Path.DirectorySeparatorChar));

        Assert.True(response.IsSuccess, response.ErrorMessage);
        Assert.Equal("reconnect", response.CommandUniqueId);
        Assert.Equal(NativeMessageType.ReconnectRepository, response.CommandType);
        var expected = saved with { Path = path, Name = "Moved folder" };
        Assert.Equal(expected, Assert.IsType<CommandResponse<KnownGitRepository>>(response).Result);
        Assert.Equal(expected, await repositories.FindByPathAsync(path));
        Assert.Equal(expected, await repositories.FindByIdAsync(saved.Id));
        Assert.Null(await repositories.FindByPathAsync(fixture.RepositoryPath));
        Assert.Equal(new[] { expected, other }, await repositories.GetAllAsync());
        Assert.Equal(saved.Id, await settings.GetSetting(SettingsResolver.CurrentGitRepositoryId));
        Assert.Empty(Directory.EnumerateFileSystemEntries(fixture.RepositoryPath));
        File.WriteAllText(Path.Combine(path, "new.txt"), "content");
        await messaging.Changed.Task.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Theory]
    [InlineData("empty", "full path")]
    [InlineData("relative", "full path")]
    [InlineData("missing", "missing or inaccessible")]
    [InlineData("child", "can’t read")]
    [InlineData("metadata", "contains .git")]
    [InlineData("broken", "missing or inaccessible")]
    [InlineData("duplicate", "already has a tab")]
    [InlineData("returned", "available again")]
    [InlineData("removed", "no longer")]
    [InlineData("stale", "saved path changed")]
    [InlineData("invalidId", "required")]
    [InlineData("invalidHead", "HEAD")]
    public async Task RejectsUnsafeOrStaleChoicesWithoutChangingEitherRepository(string scenario, string message)
    {
        using var fixture = new KnownRepositoryFixture();
        var saved = await fixture.Repositories.RegisterAsync(fixture.RepositoryPath);
        var path = CreateRoot(fixture, "candidate");
        var marker = Path.Combine(path, "keep.txt");
        File.WriteAllText(marker, "untouched");
        var head = Path.Combine(path, ".git", "HEAD");
        var command = Command(saved, path);
        switch (scenario)
        {
            case "empty": command.Arguments!.NewPath = "  "; break;
            case "relative": command.Arguments!.NewPath = "candidate"; break;
            case "missing": command.Arguments!.NewPath = Path.Combine(path, "missing"); break;
            case "child": command.Arguments!.NewPath = Directory.CreateDirectory(Path.Combine(path, "sub")).FullName; break;
            case "metadata": command.Arguments!.NewPath = Path.Combine(path, ".git"); break;
            case "broken": File.Delete(head); break;
            case "duplicate": await fixture.Repositories.RegisterAsync(path); break;
            case "returned": CreateRoot(fixture, "Repository"); break;
            case "removed": await fixture.Repositories.RemoveAsync(saved.Id); break;
            case "stale": command.Arguments!.ExpectedPath = path; break;
            case "invalidId": command.Arguments!.KnownRepositoryId = Guid.Empty; break;
            case "invalidHead": File.WriteAllText(head, "not a reference"); break;
        }

        var before = await fixture.Repositories.GetAllAsync();
        var order = new KnownGitRepositoryOrderRepository(fixture.Context);
        var beforeOrder = await order.GetOrderAsync();
        var initialHead = File.Exists(head) ? File.ReadAllText(head) : null;
        var response = await ResolveAsync(fixture, command);

        Assert.False(response.IsSuccess);
        Assert.Contains(message, response.ErrorMessage);
        Assert.Equal(before, await fixture.Repositories.GetAllAsync());
        Assert.Equal(beforeOrder, await order.GetOrderAsync());
        Assert.Equal(before.SingleOrDefault(row => row.Path == path), await fixture.Repositories.FindByPathAsync(path));
        Assert.Equal(before.SingleOrDefault(row => row.Id == saved.Id),
            await fixture.Repositories.FindByPathAsync(fixture.RepositoryPath));
        Assert.Equal(initialHead, File.Exists(head) ? File.ReadAllText(head) : null);
        Assert.Equal("untouched", File.ReadAllText(marker));
        Assert.False(Directory.Exists(Path.Combine(path, "missing")));
    }

    [Fact]
    public async Task FailedAttemptCanBeRetriedWithALinkedWorktreeAndKeepsACustomName()
    {
        using var fixture = new KnownRepositoryFixture();
        var saved = await fixture.Repositories.AddAsync(new KnownGitRepository
        {
            Id = Guid.NewGuid(), Name = "Saved name", Path = fixture.RepositoryPath,
        });
        Directory.Delete(fixture.RepositoryPath);
        var linked = Directory.CreateDirectory(Path.Combine(fixture.RootPath, "linked"));
        File.WriteAllText(Path.Combine(linked.FullName, ".git"), "gitdir: ../admin");
        var command = Command(saved, linked.FullName);
        var failed = await ResolveAsync(fixture, command);
        Assert.False(failed.IsSuccess);
        Assert.Contains("missing", failed.ErrorMessage);
        Assert.Equal(saved, Assert.Single(await fixture.Repositories.GetAllAsync()));

        var admin = Directory.CreateDirectory(Path.Combine(fixture.RootPath, "admin"));
        File.WriteAllText(Path.Combine(admin.FullName, "HEAD"), "ref: refs/heads/topic");
        File.WriteAllText(Path.Combine(admin.FullName, "commondir"), "../shared");
        Directory.CreateDirectory(Path.Combine(fixture.RootPath, "shared", "objects"));
        var success = await ResolveAsync(fixture, command);
        Assert.True(success.IsSuccess, success.ErrorMessage);
        Assert.False(Directory.Exists(fixture.RepositoryPath));
        Assert.Equal(saved with { Path = linked.FullName }, Assert.Single(await fixture.Repositories.GetAllAsync()));
    }

    [Fact]
    public async Task TwoConcurrentMovesOfTheSameTabCanCommitOnlyOnce()
    {
        using var fixture = new KnownRepositoryFixture();
        var saved = await fixture.Repositories.RegisterAsync(fixture.RepositoryPath);
        var first = CreateRoot(fixture, "first");
        var second = CreateRoot(fixture, "second");
        var replies = await Task.WhenAll(
            ResolveAsync(fixture, Command(saved, first)),
            ResolveAsync(fixture, Command(saved, second)));
        var failure = Assert.Single(replies, reply => !reply.IsSuccess);
        Assert.Contains("saved path changed", failure.ErrorMessage);
        var success = Assert.Single(replies, reply => reply.IsSuccess);
        var winner = Assert.Single(await fixture.Repositories.GetAllAsync());
        Assert.Equal(winner, Assert.IsType<CommandResponse<KnownGitRepository>>(success).Result);
        Assert.Equal(saved.Id, winner.Id);
        Assert.Equal(winner, await fixture.Repositories.FindByPathAsync(winner.Path!));
        Assert.Null(await fixture.Repositories.FindByPathAsync(winner.Path == first ? second : first));
        Assert.Null(await fixture.Repositories.FindByPathAsync(fixture.RepositoryPath));
    }

    [Fact]
    public async Task ReconnectFindsTheOriginalWhenADifferentCheckoutOccupiesItsOldPath()
    {
        using var fixture = new KnownRepositoryFixture();
        var root = CreateRoot(fixture, "Repository");
        var saved = await fixture.Repositories.RegisterAsync(root);
        var moved = Path.Combine(fixture.RootPath, "moved");
        Directory.Move(root, moved);
        CreateRoot(fixture, "Repository");
        var sentinel = Path.Combine(root, "unrelated.txt");
        File.WriteAllText(sentinel, "keep");

        var result = await ResolveAsync(fixture, Command(saved, moved));

        Assert.True(result.IsSuccess, result.ErrorMessage);
        fixture.Reopen();
        var restored = await fixture.Repositories.FindByIdAsync(saved.Id);
        Assert.Equal(moved, restored.Path);
        Assert.Null(await fixture.Repositories.FindByPathAsync(root));
        Assert.Equal("keep", File.ReadAllText(sentinel));
        Directory.Move(moved, Path.Combine(fixture.RootPath, "away"));
        CreateRoot(fixture, "moved");
        var error = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await fixture.Repositories.FindByIdAsync(saved.Id));
        Assert.Contains("different checkout", error.Message);
        Assert.Equal(restored, Assert.Single(await fixture.Repositories.GetAllAsync()));
    }

    private static async Task<CommandResponseBase> ResolveAsync(
        KnownRepositoryFixture fixture, NativeCommand<ReconnectRepositoryArguments> command)
    {
        using var watcher = new WorkingTreeWatcherService(new Changes(), fixture.Repositories);
        return await new ReconnectRepositoryCommandResolver(fixture.Repositories,
            new SettingsManager(fixture.Context), watcher).Resolve(command);
    }

    private static NativeCommand<ReconnectRepositoryArguments> Command(KnownGitRepository saved, string newPath) =>
        new()
        {
            CommandType = NativeMessageType.ReconnectRepository,
            CommandUniqueId = "reconnect",
            Arguments = new ReconnectRepositoryArguments
            {
                KnownRepositoryId = saved.Id, ExpectedPath = saved.Path!, NewPath = newPath,
            },
        };

    private static string CreateRoot(KnownRepositoryFixture fixture, string name)
    {
        var path = Path.Combine(fixture.RootPath, name);
        Directory.CreateDirectory(Path.Combine(path, ".git", "objects"));
        File.WriteAllText(Path.Combine(path, ".git", "HEAD"), "ref: refs/heads/main\n");
        return path;
    }

    private sealed class Changes : INativeMessaging
    {
        public bool HasWindow => true;
        public TaskCompletionSource Changed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public void Send<T>(NativeMessageType type, NativeMessageResponse<T> response,
            JsonTypeInfo<NativeMessageResponse<T>> jsonTypeInfo) => Record(type);

        public void Send<T>(NativeMessageType type, T body,
            JsonTypeInfo<NativeMessageResponse<T>> jsonTypeInfo) => Record(type);

        private void Record(NativeMessageType type)
        {
            if (type == NativeMessageType.WorkingTreeChanged) Changed.TrySetResult();
        }
    }
}
