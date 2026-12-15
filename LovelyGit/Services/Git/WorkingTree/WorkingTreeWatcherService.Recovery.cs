using System.Diagnostics;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

namespace ExpressThat.LovelyGit.Services.Git.WorkingTree;

internal sealed partial class WorkingTreeWatcherService
{
    internal TimeProvider RecoveryClock { get; init; } = TimeProvider.System;
    internal Func<string, Task<string?>> CheckRecoveryAsync { get; init; } = RepositoryRootCheck.GetErrorAsync;
    internal Func<string, FileSystemWatcher> CreateEntryWatcher { get; init; } = static path => new(path);

    // Called under _lock only when a required directory cannot be watched.
    // A healthy checkout and an ordinary missing folder use no retry timer.
    private void WaitForVolume(WatchedLocation location)
    {
        if (location.Probe != null || !Path.IsPathFullyQualified(location.Path)) return;
        location.Probe = new RecoveryProbe(this, location);
        location.Probe.Schedule();
    }

    private sealed class RecoveryProbe : IDisposable
    {
        private readonly WorkingTreeWatcherService _owner;
        private readonly WatchedLocation _location;
        private readonly ITimer _timer;
        private int _seconds = 2;

        public RecoveryProbe(WorkingTreeWatcherService owner, WatchedLocation location)
        {
            _owner = owner;
            _location = location;
            _timer = owner.RecoveryClock.CreateTimer(
                static state => _ = ((RecoveryProbe)state!).TryRecoverAsync(), this,
                Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        }

        public void Dispose() => _timer.Dispose();

        public void Schedule()
        {
            _timer.Change(TimeSpan.FromSeconds(_seconds), Timeout.InfiniteTimeSpan);
            _seconds = Math.Min(_seconds * 2, 30);
        }

        private async Task TryRecoverAsync()
        {
            lock (_owner._lock)
            {
                if (_location.Probe != this) return;
            }

            // Offline network I/O must not own the switch gate or the watcher
            // lock. A one-shot timer cannot start a second overlapping check.
            var ready = false;
            try
            {
                ready = await _owner.CheckRecoveryAsync(_location.Path).ConfigureAwait(false) == null;
            }
            catch (Exception error)
            {
                Trace.TraceWarning("Could not recheck the disconnected repository: {0}", error.Message);
            }

            lock (_owner._lock)
            {
                if (_location.Probe != this) return;
                if (ready) _owner.QueueLocationChange(_location);
                else Schedule();
            }
        }
    }
}
