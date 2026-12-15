using System.Diagnostics;
using ExpressThat.LovelyGit.Services.Git.WorkingTree.Models;
using ExpressThat.LovelyGit.Services.NativeMessaging;

namespace ExpressThat.LovelyGit.Services.Git.WorkingTree;

internal sealed partial class WorkingTreeWatcherService
{
    private readonly SemaphoreSlim _switchGate = new(1, 1);
    private WatchedLocation? _location;

    // The saved tab remains selected even when the actual file watchers
    // cannot open the repository. Its parent can signal a later restoration.
    private sealed class WatchedLocation(Guid id, string path)
    {
        public Guid Id { get; } = id;
        public string Path { get; } = path;
        public FileSystemWatcher? Parent { get; set; }
        public bool WatchingAncestor { get; set; }
        public RecoveryProbe? Probe { get; set; }
        public List<FileSystemWatcher> Recovery { get; } = [];

        public void StopRecovery()
        {
            Probe?.Dispose();
            Probe = null;
            foreach (var watcher in Recovery) watcher.Dispose();
            Recovery.Clear();
        }

        public Task? Pending { get; set; }
    }

    public async Task SwitchActiveRepositoryAsync(Guid? repositoryId)
    {
        await _switchGate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (repositoryId is not { } id || id == Guid.Empty)
            {
                Deselect();
                return;
            }

            string? path;
            try
            {
                var repository = await _knownGitRepositorysRepository.FindSavedEntryAsync(id).ConfigureAwait(false);
                path = repository?.Path;
            }
            catch (Exception exception)
            {
                Trace.TraceWarning("Could not find active repository: {0}", exception);
                Deselect();
                return;
            }

            if (string.IsNullOrWhiteSpace(path))
            {
                Deselect();
                return;
            }

            await SelectAsync(id, path).ConfigureAwait(false);
        }
        finally
        {
            _switchGate.Release();
        }
    }

    public async Task SwitchActiveRepositoryAsync(Guid repositoryId, string repositoryPath)
    {
        await _switchGate.WaitAsync().ConfigureAwait(false);
        try
        {
            await SelectAsync(repositoryId, repositoryPath).ConfigureAwait(false);
        }
        finally
        {
            _switchGate.Release();
        }
    }

    private void Deselect()
    {
        lock (_lock)
        {
            if (_disposed) return;
            ClearLocationCore();
            StopActiveWatchersCore();
        }
    }

    private void ClearLocationCore()
    {
        var previous = _location;
        _location = null;
        previous?.Parent?.Dispose();
        previous?.StopRecovery();
    }

    private Task SelectAsync(Guid id, string path)
    {
        lock (_lock)
        {
            ThrowIfDisposed();
            if (_location?.Id != id || _location.Path != path)
            {
                ClearLocationCore();
                StopActiveWatchersCore();
                _location = new WatchedLocation(id, path);
            }
            EnsureParentWatch(_location);
        }
        return OpenSelectedRepositoryAsync(id, path);
    }

    // A disconnected volume may take the parent watch down as well. An
    // availability report can only repair watches for the selected path.
    public async Task UpdateAvailabilityAsync(Guid id, string path, bool available)
    {
        await _switchGate.WaitAsync().ConfigureAwait(false);
        try
        {
            lock (_lock)
            {
                if (_disposed || _location?.Id != id || _location.Path != path) return;
                if (!available)
                {
                    EnsureParentWatch(_location, verifyParent: true);
                    var paths = _metadata?.Paths;
                    if (_activeRepositoryId == id) StopActiveWatchersCore();
                    WatchForMetadata(_location, paths?.WorktreeGitDirectory, paths?.GitDirectory);
                    return;
                }
                // A successful retry can open the restored checkout before the
                // ancestor notification fires. Reopening it again would discard
                // the first batch of edits made after the retry.
                if ((_location.WatchingAncestor || _location.Probe != null) && Directory.Exists(path))
                    _location.Pending = null;
                EnsureParentWatch(_location);
                if (_activeRepositoryId == id) return;
            }
            await OpenSelectedRepositoryAsync(id, path).ConfigureAwait(false);
        }
        finally
        {
            _switchGate.Release();
        }
    }

    private async Task RefreshLocationAsync(WatchedLocation location, Task pending)
    {
        try
        {
            // A rename and a watcher error can both describe the same move.
            await pending.ConfigureAwait(false);
            await _switchGate.WaitAsync().ConfigureAwait(false);
            try
            {
                lock (_lock)
                {
                    if (_disposed || _location != location || location.Pending != pending) return;
                    location.Pending = null;
                    StopActiveWatchersCore();
                    EnsureParentWatch(location, verifyParent: true);
                }

                if (Directory.Exists(location.Path))
                {
                    await OpenSelectedRepositoryAsync(location.Id, location.Path).ConfigureAwait(false);
                }
                else
                {
                    lock (_lock)
                    {
                        if (!_disposed && _location == location && location.Parent == null)
                            WaitForVolume(location);
                    }
                }
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException
                                          or NotSupportedException)
            {
                Trace.TraceWarning("Could not restart repository watchers: {0}", error.Message);
                StopActiveWatchers();
            }
            finally
            {
                _switchGate.Release();
            }

            lock (_lock)
            {
                if (_disposed || _location != location) return;
            }
            _nativeMessaging.Send(
                NativeMessageType.RepositoryLocationChanged,
                new RepositoryLocationNotification { RepositoryId = location.Id },
                NativeMessagingJsonContext.Default.NativeMessageResponseRepositoryLocationNotification);
        }
        catch (Exception error)
        {
            Trace.TraceWarning("Could not refresh repository location: {0}", error);
        }
    }
}
