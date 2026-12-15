using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

namespace ExpressThat.LovelyGit.Services.Git.WorkingTree;

// Give Git its real object database and configuration, but a private worktree
// and index. Only copy the selected file, never the rest of the checkout.
internal sealed class ConflictToolSnapshot : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("lovelygit-merge-");
    private bool _retain;

    private ConflictToolSnapshot() { }

    public string IndexDirectory => _directory.FullName;
    public string IndexPath => Path.Combine(IndexDirectory, "index");
    public string WorkTreeDirectory => Path.Combine(IndexDirectory, "worktree");

    public IReadOnlyDictionary<string, string?> EnvironmentForGit(string gitDirectory) =>
        new Dictionary<string, string?>
        {
            ["GIT_DIR"] = gitDirectory,
            ["GIT_WORK_TREE"] = WorkTreeDirectory,
            ["GIT_INDEX_FILE"] = IndexPath,
            ["GIT_LITERAL_PATHSPECS"] = "1",
        };

    public static async Task<ConflictToolSnapshot> CreateAsync(
        GitRepositoryPaths paths, string path, CancellationToken token)
    {
        var original = ConflictResultWriter.ResolveFile(paths.WorkTreeDirectory, path);
        var snapshot = new ConflictToolSnapshot();
        try
        {
            var target = WorkingTreePath.Resolve(snapshot.WorkTreeDirectory, path);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            if (File.Exists(original))
                await CopyAsync(original, target, token).ConfigureAwait(false);
            await CopyAsync(Path.Combine(paths.WorktreeGitDirectory, "index"), snapshot.IndexPath, token)
                .ConfigureAwait(false);
            return snapshot;
        }
        catch
        {
            snapshot.Dispose();
            throw;
        }
    }

    public static async Task CopyAsync(string source, string destination, CancellationToken token)
    {
        await using var input = File.Open(source, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        await using var output = File.Open(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        await input.CopyToAsync(output, token).ConfigureAwait(false);
    }

    public string PreserveResult(string target)
    {
        var recovery = Path.Combine(Path.GetTempPath(), $"lovelygit-merge-result-{Guid.NewGuid():N}.tmp");
        try
        {
            File.Move(target, recovery);
            return recovery;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // An editor may still hold the file open. Don't discard it on disposal.
            _retain = true;
            return target;
        }
    }

    public void Dispose()
    {
        if (_retain) return;
        try
        {
            if (Directory.Exists(IndexDirectory)) _directory.Delete(recursive: true);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Trace.TraceWarning("Could not remove temporary merge files: {0}", error);
        }
    }
}
