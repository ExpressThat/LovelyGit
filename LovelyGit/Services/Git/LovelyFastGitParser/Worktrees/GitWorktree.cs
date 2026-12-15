namespace ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Worktrees;

internal sealed record GitWorktree(
    string Path,
    string? BranchName,
    bool IsCurrent,
    bool IsLocked,
    string LockReason)
{
    public string AdminDirectory { get; init; } = string.Empty;
    public bool IsMain { get; init; }
    public string Head { get; init; } = string.Empty;
    public string? UnavailableReason { get; init; }
}
