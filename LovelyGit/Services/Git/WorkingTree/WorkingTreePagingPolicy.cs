namespace ExpressThat.LovelyGit.Services.Git.WorkingTree;

internal static class WorkingTreePagingPolicy
{
    public const int MaximumEagerChanges = 1_000;

    public static bool ShouldPreloadChanges(int count) => count <= MaximumEagerChanges;
}
