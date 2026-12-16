using ExpressThat.LovelyGit.Services.Data.Repositorys;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.WorkingTree.Models;
using ExpressThat.LovelyGit.Services.NativeMessaging;
using System.Diagnostics;

namespace ExpressThat.LovelyGit.Services.Git.WorkingTree;

internal sealed partial class WorkingTreeWatcherService : IDisposable
{
    private static readonly TimeSpan WorkTreeDebounceDelay = TimeSpan.FromMilliseconds(50);
    private static readonly TimeSpan AddedChangeSuppressionWindow = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan DuplicateChangeSuppressionWindow = TimeSpan.FromMilliseconds(100);
    private static readonly TimeSpan GraphDebounceDelay = TimeSpan.FromMilliseconds(200);
    private static readonly TimeSpan LargeWorkTreePollInterval = TimeSpan.FromSeconds(5);
    private const int MaximumOptimisticObservedChanges = 25;
    private const ulong FnvOffsetBasis = 14695981039346656037;
    private const ulong FnvPrime = 1099511628211;
    private readonly INativeMessaging _nativeMessaging;
    private readonly KnownGitRepositorysRepository _knownGitRepositorysRepository;
    private readonly WorkingTreeWatcherSuppressionCoordinator _suppressionCoordinator;
    private readonly IDisposable _suppressionSubscription;
    private readonly object _lock = new();
    private readonly List<FileSystemWatcher> _watchers = new();
    private readonly HashSet<string> _watchedWorkTreePaths = new(StringComparer.OrdinalIgnoreCase);
    private readonly GitIgnoreMatcherCache _ignoreMatcherCache = new();
    private readonly Timer _workTreeDebounceTimer;
    private readonly TimeProvider _graphClock;
    private readonly ITimer _graphDebounceTimer;
    private long? _lastGraphChange;
    private MetadataChange _pendingGraphChanges;
    private MetadataPaths? _metadata;
    private CancellationTokenSource? _workTreePollCancellation;
    private readonly List<WorkingTreeChangedFile> _pendingObservedChanges = new();
    private bool _omitObservedChanges;
    private readonly Dictionary<string, RecentObservedChange> _recentObservedChanges =
        new(StringComparer.Ordinal);
    private readonly Timer _recentObservedChangesCleanupTimer;
    private Guid? _activeRepositoryId;
    private string? _activeRepositoryPath;
    private string? _activeGitDirectory;
    private string? _activeWorkTreeDirectory;
    private GitIgnoreMatcher? _ignoreMatcher;
    private string? _headSnapshot;
    private ulong? _workTreeSnapshot;
    private int _generation;
    private int _graphGeneration;
    private bool _disposed;

    private readonly record struct RecentObservedChange(string Status, long Timestamp);

    public WorkingTreeWatcherService(
        INativeMessaging nativeMessaging,
        KnownGitRepositorysRepository knownGitRepositorysRepository,
        WorkingTreeWatcherSuppressionCoordinator? suppressionCoordinator = null,
        TimeProvider? graphClock = null)
    {
        _nativeMessaging = nativeMessaging;
        _knownGitRepositorysRepository = knownGitRepositorysRepository;
        _suppressionCoordinator = suppressionCoordinator ?? new();
        _suppressionSubscription = _suppressionCoordinator.Subscribe(ChangeNotificationSuppression);
        _workTreeDebounceTimer = new Timer(
            static state => ((WorkingTreeWatcherService)state!).SendInvalidation(),
            this,
            Timeout.InfiniteTimeSpan,
            Timeout.InfiniteTimeSpan);
        _graphClock = graphClock ?? TimeProvider.System;
        _graphDebounceTimer = _graphClock.CreateTimer(
            static state => _ = ((WorkingTreeWatcherService)state!).SendGraphInvalidationAsync(),
            this,
            Timeout.InfiniteTimeSpan,
            Timeout.InfiniteTimeSpan);
        _recentObservedChangesCleanupTimer = new Timer(
            static state => ((WorkingTreeWatcherService)state!).ExpireRecentObservedChanges(),
            this,
            Timeout.InfiniteTimeSpan,
            Timeout.InfiniteTimeSpan);
    }

    private async Task OpenSelectedRepositoryAsync(Guid repositoryId, string repositoryPath)
    {
        lock (_lock)
        {
            if (_activeRepositoryId == repositoryId
                && string.Equals(_activeRepositoryPath, repositoryPath, StringComparison.Ordinal))
            {
                return;
            }
        }

        // Discovery can fail just before the last missing file is restored.
        // Recheck once per new watch set. A partial repair can reveal the
        // admin directory and then the common directory of a linked worktree.
        (string? Admin, string? Common)? watched = null;
        const int maximumRecoveryStages = 3;
        GitRepositoryPaths paths;
        string? headSnapshot;
        for (var attempt = 0; ; attempt++)
        {
            string? admin = null;
            string? common = null;
            try
            {
                var location = await GitRepositoryDiscovery.ResolveWorktreeAsync(repositoryPath, CancellationToken.None)
                    .ConfigureAwait(false);
                admin = location.Admin;
                paths = await location.ResolvePathsAsync(CancellationToken.None).ConfigureAwait(false);
                common = paths.GitDirectory;
                headSnapshot = await ReadHeadSnapshotAsync(paths).ConfigureAwait(false);
                if (headSnapshot != null) break;
            }
            catch (Exception exception)
            {
                Trace.TraceWarning("Working tree watcher could not open active repository: {0}", exception);
            }

            lock (_lock)
            {
                if (_disposed || _location == null || watched == (admin, common)) return;
                StopActiveWatchersCore();
                WatchForMetadata(_location, admin, common);
                if (_location.Recovery.Count == 0 || attempt + 1 >= maximumRecoveryStages) return;
                watched = (admin, common);
            }
        }

        var metadata = new MetadataPaths(paths);
        var workTreeWatchRoots = GetWorkTreeWatchRoots(paths.WorkTreeDirectory);
        lock (_lock)
        {
            ThrowIfDisposed();
            StopActiveWatchersCore();
            _activeRepositoryId = repositoryId;
            _activeRepositoryPath = repositoryPath;
            _activeGitDirectory = paths.GitDirectory;
            _activeWorkTreeDirectory = paths.WorkTreeDirectory;
            _ignoreMatcher = null;
            _metadata = metadata;
            _headSnapshot = headSnapshot;
            _workTreeSnapshot = null;

            AddWorkTreeWatchers(workTreeWatchRoots);
            if (!IncludesGitDirectory(paths))
            {
                AddWatcher(paths.GitDirectory, "*", includeSubdirectories: false);
                var registry = Path.Combine(paths.GitDirectory, "worktrees");
                AddWatcher(registry, "*", includeSubdirectories: true);
                if (!paths.GitDirectory.Equals(paths.WorktreeGitDirectory, PathComparison) &&
                    !registry.Equals(Path.GetDirectoryName(paths.WorktreeGitDirectory), PathComparison))
                {
                    AddWatcher(paths.WorktreeGitDirectory, "*", includeSubdirectories: false);
                }
                var refsPath = Path.Combine(paths.GitDirectory, "refs");
                if (Directory.Exists(refsPath))
                {
                    AddWatcher(refsPath, "*", includeSubdirectories: true);
                }
                var infoPath = Path.Combine(paths.GitDirectory, "info");
                if (Directory.Exists(infoPath))
                {
                    AddWatcher(infoPath, "exclude", includeSubdirectories: false);
                }
            }

            _notificationsSuppressed = _suppressionCoordinator.IsSuppressed(repositoryId);
            if (_notificationsSuppressed) SetWatchersEnabled(false);
        }

        _ = RefreshIgnoreMatcherAsync();
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            ClearLocationCore();
            StopActiveWatchersCore();
        }

        _suppressionSubscription.Dispose();
        _workTreeDebounceTimer.Dispose();
        _graphDebounceTimer.Dispose();
        _recentObservedChangesCleanupTimer.Dispose();
    }

}
