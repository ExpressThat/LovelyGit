using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;

namespace LovelyGit.Tests.Git.WorkingTree;

public sealed class GitMaintenanceSchedulerTests
{
    [Fact]
    public async Task Schedule_RunsMaintenanceOnTheOwnedBackgroundWorker()
    {
        var completed = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var scheduler = CreateScheduler((path, _) =>
        {
            completed.TrySetResult(path);
            return Task.CompletedTask;
        });
        await scheduler.StartAsync(CancellationToken.None);

        Schedule(scheduler, "C:/disposable/repository");

        Assert.Equal("C:/disposable/repository", await completed.Task.WaitAsync(TimeSpan.FromSeconds(2)));
        await scheduler.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task RunnerFailure_DoesNotPreventTheNextMaintenanceRequest()
    {
        var calls = 0;
        var completed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var scheduler = CreateScheduler((_, _) =>
        {
            if (Interlocked.Increment(ref calls) == 1)
            {
                throw new InvalidOperationException("maintenance failed");
            }

            completed.TrySetResult();
            return Task.CompletedTask;
        });
        await scheduler.StartAsync(CancellationToken.None);

        Schedule(scheduler, "first");
        await WaitForAsync(() => Volatile.Read(ref calls) == 1);
        Schedule(scheduler, "second");

        await completed.Task.WaitAsync(TimeSpan.FromSeconds(2));
        Assert.Equal(2, calls);
        await scheduler.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task QueuedBurstUsesOnlyTheNewestVerificationForEachCheckout()
    {
        var calls = new List<string>();
        var completed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var verifications = 0;
        using var scheduler = CreateScheduler((path, _) =>
        {
            calls.Add(path);
            if (path == "last") completed.TrySetResult();
            return Task.CompletedTask;
        });
        var repeated = new GitRepositoryPaths("common", "admin", "repeated");
        for (var i = 0; i < 20; i++)
        {
            scheduler.Schedule(repeated, _ =>
            {
                verifications++;
                return ValueTask.FromResult(repeated);
            });
        }
        var changed = new GitRepositoryPaths("common", "linked", "changed");
        scheduler.Schedule(changed, _ => ValueTask.FromResult(changed));
        scheduler.Schedule(changed, _ => ValueTask.FromResult(changed with { GitDirectory = "other" }));
        Schedule(scheduler, "last");
        await scheduler.StartAsync(default);
        await completed.Task.WaitAsync(TimeSpan.FromSeconds(2));
        await scheduler.StopAsync(default);

        Assert.Equal(1, verifications);
        Assert.Equal(["repeated", "last"], calls);
    }

    [Fact]
    public async Task StoppingDuringVerificationDoesNotLaunchAnyQueuedWork()
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = new List<string>();
        using var scheduler = CreateScheduler((path, _) =>
        {
            calls.Add(path);
            return Task.CompletedTask;
        });
        var paths = new GitRepositoryPaths("common", "admin", "active");
        scheduler.Schedule(paths, async token =>
        {
            entered.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return paths;
        });
        Schedule(scheduler, "next");

        await scheduler.StartAsync(default);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(2));
        await scheduler.StopAsync(default);

        Assert.Empty(calls);
    }

    [Fact]
    public async Task Stop_CancelsActiveMaintenance()
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cancelled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var scheduler = CreateScheduler(async (_, cancellationToken) =>
        {
            entered.TrySetResult();
            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                cancelled.TrySetResult();
                throw;
            }
        });
        await scheduler.StartAsync(CancellationToken.None);
        Schedule(scheduler, "active");
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(2));

        await scheduler.StopAsync(CancellationToken.None);

        await cancelled.Task.WaitAsync(TimeSpan.FromSeconds(2));
    }

    private static void Schedule(GitMaintenanceScheduler scheduler, string path)
    {
        var paths = new GitRepositoryPaths(path, path, path);
        scheduler.Schedule(paths, _ => ValueTask.FromResult(paths));
    }

    private static GitMaintenanceScheduler CreateScheduler(
        Func<string, CancellationToken, Task> runner) => new(runner, TimeSpan.Zero);

    private static async Task WaitForAsync(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        while (!condition())
        {
            await Task.Delay(10, timeout.Token);
        }
    }
}
