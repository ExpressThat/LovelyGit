using System.Text;
using CliWrap;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.WorkingTree.Models;

namespace ExpressThat.LovelyGit.Services.Git.WorkingTree;

internal sealed class WorkingTreePagedStatusService : IDisposable
{
    public const int MaximumPageSize = 500;
    internal const int MaximumRetainedSnapshots = 4;
    private readonly GitCliService _gitCliService;
    private readonly object _lock = new();
    private readonly SemaphoreSlim _operationGate = new(1, 1);
    private readonly LinkedList<Guid> _snapshotOrder = new();
    private readonly Dictionary<Guid, WorkingTreeStatusSnapshot> _snapshots = new();
    private readonly Dictionary<string, Guid> _snapshotByRepository =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly string _tempDirectory;
    private bool _disposed;

    public WorkingTreePagedStatusService(GitCliService gitCliService)
    {
        _gitCliService = gitCliService;
        _tempDirectory = Path.Combine(
            Path.GetTempPath(),
            "LovelyGit",
            "working-tree-pages",
            $"{Environment.ProcessId}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDirectory);
    }

    public async Task<WorkingTreeChangesPageResponse> GetPageAsync(
        string repositoryPath,
        Guid? snapshotId,
        WorkingTreePageGroup group,
        int offset,
        int limit,
        CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (offset < 0) throw new ArgumentOutOfRangeException(nameof(offset));
        if (limit is < 1 or > MaximumPageSize)
            throw new ArgumentOutOfRangeException(nameof(limit));
        await _operationGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            var normalizedRepository = Path.TrimEndingDirectorySeparator(
                Path.GetFullPath(repositoryPath));
            var snapshot = snapshotId is Guid id
                ? GetSnapshot(id, normalizedRepository)
                : await CreateSnapshotAsync(normalizedRepository, cancellationToken).ConfigureAwait(false);
            var total = group == WorkingTreePageGroup.Staged
                ? snapshot.StagedCount
                : snapshot.WorkingCount;
            var files = offset >= total
                ? new List<WorkingTreeChangedFile>()
                : WorkingTreeStatusSnapshotPageReader.ReadPage(snapshot, group, offset, limit);
            return CreateResponse(snapshot, group, offset, files);
        }
        finally
        {
            _operationGate.Release();
        }
    }

    private async Task<WorkingTreeStatusSnapshot> CreateSnapshotAsync(
        string repositoryPath,
        CancellationToken cancellationToken)
    {
        var paths = await GitRepositoryDiscovery
            .ResolveRepositoryPathsAsync(repositoryPath, cancellationToken)
            .ConfigureAwait(false);
        var id = Guid.NewGuid();
        var prefix = Path.Combine(_tempDirectory, id.ToString("N"));
        var rawPath = prefix + ".status";
        var error = new StringBuilder();
        try
        {
            var result = await _gitCliService
                .CreateCommand(
                    ["--no-optional-locks", "status", "--porcelain=v1", "-z", "--untracked-files=all"],
                    paths.WorkTreeDirectory,
                    validateExitCode: false)
                .WithStandardOutputPipe(PipeTarget.ToFile(rawPath))
                .WithStandardErrorPipe(PipeTarget.ToStringBuilder(error))
                .ExecuteAsync(cancellationToken)
                .ConfigureAwait(false);
            if (result.ExitCode != 0)
                throw new InvalidOperationException(FirstNonEmptyLine(error) ?? "Git status failed.");
            var counts = WorkingTreeStatusSnapshotIndexer.Build(
                rawPath,
                prefix + ".staged",
                prefix + ".unstaged",
                prefix + ".untracked",
                prefix + ".unmerged",
                cancellationToken);
            var snapshot = CreateSnapshot(id, repositoryPath, prefix, counts);
            InstallSnapshot(snapshot);
            return snapshot;
        }
        catch
        {
            DeletePrefix(prefix);
            throw;
        }
    }

    private static WorkingTreeStatusSnapshot CreateSnapshot(
        Guid id,
        string repositoryPath,
        string prefix,
        WorkingTreeStatusSnapshotIndexer.SnapshotCounts counts) => new()
    {
        Id = id,
        RepositoryPath = repositoryPath,
        RawPath = prefix + ".status",
        StagedIndexPath = prefix + ".staged",
        UnstagedIndexPath = prefix + ".unstaged",
        UntrackedIndexPath = prefix + ".untracked",
        UnmergedIndexPath = prefix + ".unmerged",
        StagedCount = counts.Staged,
        UnstagedCount = counts.Unstaged,
        UntrackedCount = counts.Untracked,
        UnmergedCount = counts.Unmerged,
    };

    private void InstallSnapshot(WorkingTreeStatusSnapshot snapshot)
    {
        var retired = new List<WorkingTreeStatusSnapshot>(2);
        lock (_lock)
        {
            if (_snapshotByRepository.TryGetValue(snapshot.RepositoryPath, out var previousId))
            {
                if (_snapshots.Remove(previousId, out var previous)) retired.Add(previous);
                _snapshotOrder.Remove(previousId);
            }

            _snapshotByRepository[snapshot.RepositoryPath] = snapshot.Id;
            _snapshots[snapshot.Id] = snapshot;
            _snapshotOrder.AddLast(snapshot.Id);
            while (_snapshotOrder.Count > MaximumRetainedSnapshots)
            {
                var oldestId = _snapshotOrder.First!.Value;
                _snapshotOrder.RemoveFirst();
                if (!_snapshots.Remove(oldestId, out var oldest)) continue;
                _snapshotByRepository.Remove(oldest.RepositoryPath);
                retired.Add(oldest);
            }
        }

        foreach (var item in retired) item.Dispose();
    }

    private WorkingTreeStatusSnapshot GetSnapshot(Guid id, string repositoryPath)
    {
        lock (_lock)
        {
            if (_snapshots.TryGetValue(id, out var snapshot) &&
                snapshot.RepositoryPath.Equals(repositoryPath, StringComparison.OrdinalIgnoreCase))
            {
                _snapshotOrder.Remove(id);
                _snapshotOrder.AddLast(id);
                return snapshot;
            }
        }

        throw new InvalidOperationException("The working-tree page is stale. Refresh and try again.");
    }

    public void Dispose()
    {
        List<WorkingTreeStatusSnapshot> snapshots;
        lock (_lock)
        {
            if (_disposed) return;
            _disposed = true;
            snapshots = _snapshots.Values.ToList();
            _snapshots.Clear();
            _snapshotByRepository.Clear();
            _snapshotOrder.Clear();
        }

        foreach (var snapshot in snapshots) snapshot.Dispose();
        try { Directory.Delete(_tempDirectory, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        _operationGate.Dispose();
    }

    private static WorkingTreeChangesPageResponse CreateResponse(
        WorkingTreeStatusSnapshot snapshot,
        WorkingTreePageGroup group,
        int offset,
        List<WorkingTreeChangedFile> files) => new()
    {
        Files = files,
        Group = group.ToString(),
        Offset = offset,
        SnapshotId = snapshot.Id,
        StagedCount = snapshot.StagedCount,
        UnmergedCount = snapshot.UnmergedCount,
        WorkingCount = snapshot.WorkingCount,
    };

    private static string? FirstNonEmptyLine(StringBuilder builder) =>
        builder.ToString().Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();

    private static void DeletePrefix(string prefix)
    {
        foreach (var extension in new[] { ".status", ".staged", ".unstaged", ".untracked", ".unmerged" })
        {
            try { File.Delete(prefix + extension); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
