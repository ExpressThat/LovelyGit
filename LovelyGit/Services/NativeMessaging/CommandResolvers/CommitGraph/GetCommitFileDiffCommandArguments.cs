using ExpressThat.LovelyGit.Services.Git.CommitGraph.Models;
using ExpressThat.LovelyGit.Services.TypeGeneration;

namespace ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.CommitGraph;

[TypeSharp]
public record GetCommitFileDiffCommandArguments
{
    public Guid RepositoryId { get; set; }
    public string CommitHash { get; set; } = string.Empty;
    public string? ComparisonCommitHash { get; set; }
    public int ParentIndex { get; set; }
    public string Path { get; set; } = string.Empty;
    public string? OldPath { get; set; }
    public CommitDiffViewMode ViewMode { get; set; } = CommitDiffViewMode.SideBySide;
    public bool IgnoreWhitespace { get; set; }
}
