using ExpressThat.LovelyGit.Services.NativeMessaging;

namespace LovelyGit.Tests.NativeMessaging;

public sealed class DeferredMemoryReclaimerTests
{
    [Fact]
    public async Task Schedule_IgnoresSmallPayload()
    {
        var collections = 0;
        using var reclaimer = new DeferredMemoryReclaimer(
            TimeSpan.FromMilliseconds(10),
            () => Interlocked.Increment(ref collections));

        reclaimer.Schedule(DeferredMemoryReclaimer.MinimumPayloadCharacters - 1);
        await Task.Delay(40);

        Assert.Equal(0, Volatile.Read(ref collections));
    }

    [Fact]
    public async Task Schedule_CollectsAfterLargePayload()
    {
        var collected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var reclaimer = new DeferredMemoryReclaimer(
            TimeSpan.FromMilliseconds(10),
            () => collected.TrySetResult());

        reclaimer.Schedule(DeferredMemoryReclaimer.MinimumPayloadCharacters);

        await collected.Task.WaitAsync(TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task Schedule_CoalescesLargePayloadBurst()
    {
        var collections = 0;
        var collected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var reclaimer = new DeferredMemoryReclaimer(
            TimeSpan.FromMilliseconds(40),
            () =>
            {
                Interlocked.Increment(ref collections);
                collected.TrySetResult();
            });

        reclaimer.Schedule(DeferredMemoryReclaimer.MinimumPayloadCharacters);
        await Task.Delay(20);
        reclaimer.Schedule(DeferredMemoryReclaimer.MinimumPayloadCharacters + 1);
        await collected.Task.WaitAsync(TimeSpan.FromSeconds(1));
        await Task.Delay(50);

        Assert.Equal(1, Volatile.Read(ref collections));
    }

    [Fact]
    public async Task Dispose_CancelsPendingCollection()
    {
        var collections = 0;
        var reclaimer = new DeferredMemoryReclaimer(
            TimeSpan.FromMilliseconds(30),
            () => Interlocked.Increment(ref collections));
        reclaimer.Schedule(DeferredMemoryReclaimer.MinimumPayloadCharacters);

        reclaimer.Dispose();
        await Task.Delay(60);

        Assert.Equal(0, Volatile.Read(ref collections));
    }

    [Fact]
    public async Task ActiveOperation_DefersPendingCollectionUntilCompletion()
    {
        var collections = 0;
        var collected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var reclaimer = new DeferredMemoryReclaimer(
            TimeSpan.FromMilliseconds(10),
            () =>
            {
                Interlocked.Increment(ref collections);
                collected.TrySetResult();
            });
        reclaimer.BeginOperation();
        reclaimer.Schedule(DeferredMemoryReclaimer.MinimumPayloadCharacters);

        await Task.Delay(40);
        Assert.Equal(0, Volatile.Read(ref collections));

        reclaimer.EndOperation();
        await collected.Task.WaitAsync(TimeSpan.FromSeconds(1));
        Assert.Equal(1, Volatile.Read(ref collections));
    }

    [Fact]
    public async Task NewOperation_PostponesScheduledCollection()
    {
        var collections = 0;
        using var reclaimer = new DeferredMemoryReclaimer(
            TimeSpan.FromMilliseconds(30),
            () => Interlocked.Increment(ref collections));
        reclaimer.Schedule(DeferredMemoryReclaimer.MinimumPayloadCharacters);
        await Task.Delay(15);

        reclaimer.BeginOperation();
        await Task.Delay(40);
        Assert.Equal(0, Volatile.Read(ref collections));

        reclaimer.EndOperation();
        await WaitForAsync(() => Volatile.Read(ref collections) == 1);
    }

    [Fact]
    public async Task CollectionFailure_IsContainedAndCanRetry()
    {
        var attempts = 0;
        var retried = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var reclaimer = new DeferredMemoryReclaimer(
            TimeSpan.FromMilliseconds(10),
            () =>
            {
                if (Interlocked.Increment(ref attempts) == 1) throw new InvalidOperationException();
                retried.TrySetResult();
            });

        reclaimer.Schedule(DeferredMemoryReclaimer.MinimumPayloadCharacters);
        await WaitForAsync(() => Volatile.Read(ref attempts) == 1);
        reclaimer.Schedule(DeferredMemoryReclaimer.MinimumPayloadCharacters);
        await retried.Task.WaitAsync(TimeSpan.FromSeconds(1));

        Assert.Equal(2, Volatile.Read(ref attempts));
    }

    private static async Task WaitForAsync(Func<bool> predicate)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(1));
        while (!predicate()) await Task.Delay(5, timeout.Token);
    }
}
