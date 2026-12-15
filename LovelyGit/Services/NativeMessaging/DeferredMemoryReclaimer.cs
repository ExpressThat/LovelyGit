namespace ExpressThat.LovelyGit.Services.NativeMessaging;

internal sealed class DeferredMemoryReclaimer : IDisposable
{
    internal const int MinimumPayloadCharacters = 256_000;
    private static readonly TimeSpan DefaultDelay = TimeSpan.FromSeconds(2);
    private readonly object _gate = new();
    private readonly Action _collect;
    private readonly TimeSpan _delay;
    private readonly ITimer _timer;
    private int _activeOperations;
    private bool _disposed;
    private bool _pending;

    public DeferredMemoryReclaimer()
        : this(DefaultDelay, Collect)
    {
    }

    internal DeferredMemoryReclaimer(TimeSpan delay, Action collect, TimeProvider? clock = null)
    {
        _delay = delay >= TimeSpan.Zero
            ? delay
            : throw new ArgumentOutOfRangeException(nameof(delay));
        _collect = collect ?? throw new ArgumentNullException(nameof(collect));
        _timer = (clock ?? TimeProvider.System).CreateTimer(
            static state => ((DeferredMemoryReclaimer)state!).Reclaim(),
            this,
            Timeout.InfiniteTimeSpan,
            Timeout.InfiniteTimeSpan);
    }

    public void Schedule(int payloadCharacters)
    {
        if (payloadCharacters < MinimumPayloadCharacters) return;
        lock (_gate)
        {
            if (_disposed) return;
            _pending = true;
            ScheduleLocked();
        }
    }

    public void BeginOperation()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _activeOperations++;
            _timer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        }
    }

    public void EndOperation()
    {
        lock (_gate)
        {
            if (_disposed || _activeOperations == 0) return;
            _activeOperations--;
            ScheduleLocked();
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            _timer.Dispose();
        }
    }

    private void Reclaim()
    {
        lock (_gate)
        {
            if (_disposed || !_pending) return;
            if (_activeOperations > 0)
            {
                ScheduleLocked();
                return;
            }
            _pending = false;
        }

        try
        {
            _collect();
        }
        catch
        {
            // Memory recovery must never affect a user operation.
        }
    }

    private void ScheduleLocked()
    {
        if (_pending && _activeOperations == 0)
            _timer.Change(_delay, Timeout.InfiniteTimeSpan);
    }

    private static void Collect()
    {
        GC.Collect(
            GC.MaxGeneration,
            GCCollectionMode.Forced,
            blocking: false,
            compacting: false);
    }
}
