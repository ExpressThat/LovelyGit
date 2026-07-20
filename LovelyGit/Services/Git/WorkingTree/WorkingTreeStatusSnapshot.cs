namespace ExpressThat.LovelyGit.Services.Git.WorkingTree;

internal sealed class WorkingTreeStatusSnapshot : IDisposable
{
    private int _disposed;

    public required Guid Id { get; init; }
    public required string RepositoryPath { get; init; }
    public required string RawPath { get; init; }
    public required string StagedIndexPath { get; init; }
    public required string UnstagedIndexPath { get; init; }
    public required string UntrackedIndexPath { get; init; }
    public required string UnmergedIndexPath { get; init; }
    public required int StagedCount { get; init; }
    public required int UnstagedCount { get; init; }
    public required int UntrackedCount { get; init; }
    public required int UnmergedCount { get; init; }

    public int WorkingCount => UnstagedCount + UntrackedCount + UnmergedCount;

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        Delete(RawPath);
        Delete(StagedIndexPath);
        Delete(UnstagedIndexPath);
        Delete(UntrackedIndexPath);
        Delete(UnmergedIndexPath);
    }

    private static void Delete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
