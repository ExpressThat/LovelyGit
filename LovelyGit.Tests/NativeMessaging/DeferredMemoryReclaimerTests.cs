using Microsoft.Extensions.Time.Testing;
using ExpressThat.LovelyGit.Services.NativeMessaging;

namespace LovelyGit.Tests.NativeMessaging;

public sealed class DeferredMemoryReclaimerTests
{
    private const int Large = DeferredMemoryReclaimer.MinimumPayloadCharacters;
    private static readonly TimeSpan Delay = TimeSpan.FromMilliseconds(40);
    private readonly FakeTimeProvider _clock = new();
    private int _collections;

    private DeferredMemoryReclaimer Create() => new(Delay, () => _collections++, _clock);

    [Fact]
    public void Schedule_IgnoresSmallPayload()
    {
        using var reclaimer = Create();
        reclaimer.Schedule(Large - 1);
        _clock.Advance(Delay * 2);
        Assert.Equal(0, _collections);
    }

    [Fact]
    public async Task Schedule_CollectsAfterLargePayload()
    {
        var collected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var reclaimer = new DeferredMemoryReclaimer(
            TimeSpan.FromMilliseconds(10),
            () => collected.TrySetResult());

        reclaimer.Schedule(Large);

        await collected.Task.WaitAsync(TimeSpan.FromSeconds(1));
    }

    [Fact]
    public void Schedule_CoalescesLargePayloadBurst()
    {
        using var reclaimer = Create();
        reclaimer.Schedule(Large);
        _clock.Advance(Delay / 2);
        reclaimer.Schedule(Large + 1);
        _clock.Advance(Delay - TimeSpan.FromTicks(1));
        Assert.Equal(0, _collections);

        _clock.Advance(TimeSpan.FromTicks(1));
        Assert.Equal(1, _collections);
        _clock.Advance(Delay * 2);
        Assert.Equal(1, _collections);
    }

    [Fact]
    public void Dispose_CancelsPendingCollection()
    {
        var reclaimer = Create();
        reclaimer.Schedule(Large);
        reclaimer.Dispose();
        reclaimer.Schedule(Large);
        _clock.Advance(Delay * 2);
        Assert.Equal(0, _collections);
    }

    [Fact]
    public void ActiveOperation_DefersPendingCollectionUntilCompletion()
    {
        using var reclaimer = Create();
        reclaimer.BeginOperation();
        reclaimer.BeginOperation();
        reclaimer.Schedule(Large);
        _clock.Advance(Delay * 2);
        reclaimer.EndOperation();
        _clock.Advance(Delay * 2);
        Assert.Equal(0, _collections);

        reclaimer.EndOperation();
        _clock.Advance(Delay);
        Assert.Equal(1, _collections);
    }

    [Fact]
    public void NewOperation_PostponesScheduledCollection()
    {
        using var reclaimer = Create();
        reclaimer.Schedule(Large);
        _clock.Advance(Delay / 2);
        reclaimer.BeginOperation();
        _clock.Advance(Delay);
        Assert.Equal(0, _collections);

        reclaimer.EndOperation();
        _clock.Advance(Delay);
        Assert.Equal(1, _collections);
    }

    [Fact]
    public void CollectionFailure_IsContainedAndCanRetry()
    {
        using var reclaimer = new DeferredMemoryReclaimer(Delay, () =>
        {
            if (++_collections == 1) throw new InvalidOperationException();
        }, _clock);

        reclaimer.Schedule(Large);
        _clock.Advance(Delay);
        Assert.Equal(1, _collections);
        reclaimer.Schedule(Large);
        _clock.Advance(Delay);
        Assert.Equal(2, _collections);
    }
}
