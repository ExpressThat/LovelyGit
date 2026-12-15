using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using ExpressThat.LovelyGit.Services.Git.WorkingTree.Models;
using ExpressThat.LovelyGit.Services.NativeMessaging;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.WorkingTree;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;
using LovelyGit.Tests.Data;
using LovelyGit.Tests.Git.RepositoryOperations;

namespace LovelyGit.Tests.NativeMessaging;

[Collection(SavedCheckoutCollection.Name)]
public sealed class SavedCommitMaintenanceTests
{
    [Theory]
    [InlineData("replace")]
    [InlineData("remove")]
    [InlineData("offline")]
    public async Task MaintenanceNeverFollowsAStalePathAfterCommit(string interruption)
    {
        using var fixture = new KnownRepositoryFixture();
        using var repo = TestRepository.CreateStaged();
        using var other = TestRepository.Create();
        using var next = TestRepository.Create();
        var store = fixture.Repositories;
        var entry = await store.RegisterAsync(repo.Path);
        var sentinel = await store.RegisterAsync(next.Path);
        var parked = Path.Combine(fixture.RootPath, "parked");
        var calls = new List<string>();
        var drained = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var scheduler = new GitMaintenanceScheduler((path, _) =>
        {
            calls.Add(path);
            if (path == next.Path) drained.TrySetResult();
            return Task.CompletedTask;
        }, TimeSpan.Zero);
        var before = await repo.GetHeadHashAsync();
        var replacementHead = await other.GetHeadHashAsync();
        await CommitAsync(repo, fixture, scheduler, entry.Id, "original");
        var after = await repo.GetHeadHashAsync();
        Assert.NotEqual(before, after);
        try
        {
            if (interruption == "remove") await store.RemoveAsync(entry.Id);
            else Directory.Move(repo.Path, parked);
            if (interruption == "replace") Directory.Move(other.Path, repo.Path);
            await store.WithVerifiedCheckoutAsync(sentinel.Id, async resolve =>
                scheduler.Schedule(await resolve(default), resolve));
            await scheduler.StartAsync(default);
            await drained.Task.WaitAsync(TimeSpan.FromSeconds(5));
            await scheduler.StopAsync(default);

            Assert.Equal([next.Path], calls);
            if (interruption == "replace")
                Assert.Equal(replacementHead, await repo.GetHeadHashAsync());
            if (interruption == "offline") Assert.False(Directory.Exists(repo.Path));
        }
        finally
        {
            if (Directory.Exists(parked))
            {
                if (Directory.Exists(repo.Path)) Directory.Move(repo.Path, other.Path);
                Directory.Move(parked, repo.Path);
            }
        }
        Assert.Equal(after, await repo.GetHeadHashAsync());
        Assert.Equal("ready", File.ReadAllText(Path.Combine(repo.Path, "shared.txt")));
        Assert.Equal("original", (await new HeadCommitMessageService().GetAsync(repo.Path, default)).Title);
    }

    [Fact]
    public async Task ReplacingACheckoutDuringAmendCannotRewriteEitherBranchOrQueueMaintenance()
    {
        using var fixture = new KnownRepositoryFixture();
        using var repo = TestRepository.CreateStaged();
        using var other = TestRepository.Create();
        var saved = await fixture.Repositories.RegisterAsync(repo.Path);
        var preview = await repo.GetHeadHashAsync();
        Assert.Equal(preview, await other.GetHeadHashAsync());
        var originalIndex = File.ReadAllBytes(Path.Combine(repo.Path, ".git", "index"));
        var otherIndex = File.ReadAllBytes(Path.Combine(other.Path, ".git", "index"));
        var parked = Path.Combine(fixture.RootPath, "old");
        var queue = new FailingQueue();
        var service = new WorkingTreeIndexService(repo.Git, queue);
        var checks = 0;
        try
        {
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                fixture.Repositories.CommitAsync(saved.Id, resolve =>
                {
                    ValueTask<GitRepositoryPaths> Swap(CancellationToken token)
                    {
                        if (++checks == 2)
                        {
                            Directory.Move(repo.Path, parked);
                            Directory.Move(other.Path, repo.Path);
                        }
                        return resolve(token);
                    }
                    return service.CommitStagedChangesAsync(Swap, "amended", "", true, false, default, preview);
                }));
            Assert.Contains("different checkout", error.Message);
            Assert.Equal(0, queue.Calls);
            Assert.Equal(preview, await repo.GetHeadHashAsync());
            Assert.Equal(otherIndex, File.ReadAllBytes(Path.Combine(repo.Path, ".git", "index")));
            Assert.Equal("base", File.ReadAllText(Path.Combine(repo.Path, "shared.txt")));
        }
        finally
        {
            if (Directory.Exists(parked))
            {
                if (Directory.Exists(repo.Path)) Directory.Move(repo.Path, other.Path);
                Directory.Move(parked, repo.Path);
            }
        }
        Assert.Equal(preview, await repo.GetHeadHashAsync());
        Assert.Equal(originalIndex, File.ReadAllBytes(Path.Combine(repo.Path, ".git", "index")));
        Assert.Equal("ready", File.ReadAllText(Path.Combine(repo.Path, "shared.txt")));
        await fixture.Repositories.RemoveAsync(saved.Id);
    }

    [Fact]
    public async Task SchedulerFailureCannotTurnASuccessfulCommitIntoARetry()
    {
        using var fixture = new KnownRepositoryFixture();
        using var repo = TestRepository.CreateStaged();
        var entry = await fixture.Repositories.RegisterAsync(repo.Path);
        var first = await repo.GetHeadHashAsync();
        var queue = new FailingQueue();
        await CommitAsync(repo, fixture, queue, entry.Id, "done");
        Assert.Equal(1, queue.Calls);
        var message = await new HeadCommitMessageService().GetAsync(repo.Path, default);
        Assert.Equal(first, message.FirstParentHash);
        Assert.Equal("done", message.Title);
        await fixture.Repositories.RemoveAsync(entry.Id);
        Assert.Empty(await fixture.Repositories.GetAllAsync());
    }

    [Fact]
    public async Task OfflinePreviewReturnsCorrelatedFailureAndCanBeRetried()
    {
        using var fixture = new KnownRepositoryFixture();
        using var repo = TestRepository.Create();
        var store = fixture.Repositories;
        var entry = await store.RegisterAsync(repo.Path);
        var preview = new GetHeadCommitMessageCommandResolver(store, new HeadCommitMessageService());
        var command = new NativeCommand<GetHeadCommitMessageCommandArguments>
        {
            CommandType = NativeMessageType.GetHeadCommitMessage,
            CommandUniqueId = "amend",
            Arguments = new() { RepositoryId = entry.Id },
        };
        var parked = Path.Combine(fixture.RootPath, "away");
        Directory.Move(repo.Path, parked);
        try
        {
            var error = await preview.Resolve(command);
            Assert.False(error.IsSuccess);
            Assert.Equal(command.CommandType, error.CommandType);
            Assert.Equal("amend", error.CommandUniqueId);
            Assert.False(string.IsNullOrWhiteSpace(error.ErrorMessage));
            Assert.False(Directory.Exists(repo.Path));
        }
        finally
        {
            Directory.Move(parked, repo.Path);
        }
        var retry = await preview.Resolve(command);
        Assert.True(retry.IsSuccess, retry.ErrorMessage);
        var response = Assert.IsType<CommandResponse<HeadCommitMessageResponse>>(retry);
        Assert.Equal(await repo.GetHeadHashAsync(), response.Result!.Hash);
    }

    private static async Task CommitAsync(
        TestRepository repo, KnownRepositoryFixture fixture, IGitMaintenanceScheduler scheduler,
        Guid id, string title)
    {
        var service = new WorkingTreeIndexService(repo.Git, scheduler);
        var result = await new CommitStagedChangesCommandResolver(fixture.Repositories, service)
            .Resolve(new NativeCommand<CommitStagedChangesCommandArguments>
            {
                CommandType = NativeMessageType.CommitStagedChanges,
                CommandUniqueId = title,
                Arguments = new() { RepositoryId = id, Title = title },
            });
        Assert.True(result.IsSuccess, result.ErrorMessage);
        Assert.Equal(title, result.CommandUniqueId);
        Assert.Equal(NativeMessageType.CommitStagedChanges, result.CommandType);
    }

    private sealed class FailingQueue : IGitMaintenanceScheduler
    {
        public int Calls { get; private set; }

        public void Schedule(GitRepositoryPaths paths, ResolveSavedCheckout resolve)
        {
            Calls++;
            throw new InvalidOperationException("queue unavailable");
        }
    }
}
