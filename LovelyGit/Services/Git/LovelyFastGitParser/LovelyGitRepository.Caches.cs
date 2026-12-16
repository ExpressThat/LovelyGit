namespace ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

internal sealed partial class LovelyGitRepository
{
    // Only the exclusive owner of an idle repository may release these readers.
    // The next traversal opens the current packs and graph lazily.
    internal void ReleaseIdleReaders()
    {
        _objectStore.RetireCurrentPackIndexes();
        _commitGraph?.Dispose();
        _commitGraph = null;
        _commitGraphInitialized = false;
    }

    public void ClearObjectCaches()
    {
        _commitCache.Clear();
        _graphCommitCache.Clear();
        _graphHeaderCache.Clear();
        _objectStore.ClearObjectCaches();
    }
}
