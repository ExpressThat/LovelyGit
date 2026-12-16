using ExpressThat.LovelyGit.Services.Git.CommitGraph.Models;

namespace ExpressThat.LovelyGit.Services.Git.CommitGraph;

internal readonly record struct CommitDiffKey(
    Guid RepositoryId,
    string CommitHash,
    string Path,
    CommitDiffViewMode ViewMode,
    bool IgnoreWhitespace,
    string? OldPath = null)
{
    public string? OldPath { get; init; } = string.IsNullOrEmpty(OldPath) ? null : OldPath;
}

internal interface ICommitFileDiffCache
{
    Task<CommitFileDiffResponse?> GetAsync(CommitDiffKey key, CancellationToken cancellationToken);
    Task<bool> HasAsync(CommitDiffKey key, CancellationToken cancellationToken);
    Task SaveAsync(CommitDiffKey key, CommitFileDiffResponse response, CancellationToken cancellationToken);
    Task RemoveAsync(CommitDiffKey key, CancellationToken cancellationToken);
    Task ClearAsync(Guid repositoryId, string commitHash, CancellationToken cancellationToken);
}
