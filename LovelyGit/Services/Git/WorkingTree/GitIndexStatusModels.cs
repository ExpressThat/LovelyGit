using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.WorkingTree.Models;

namespace ExpressThat.LovelyGit.Services.Git.WorkingTree;

internal sealed record GitIndexStatusScan(
    WorkingTreeChangesResponse Response,
    GitObjectId? RootTreeId,
    HashSet<string> RootTrackedFiles,
    bool RequiresGitStatus = false);

internal readonly record struct GitIndexStatusEntry(
    string Path,
    int Stage,
    uint FileSize,
    DateTime ModifiedUtc,
    uint Mode,
    bool AssumeUnchanged,
    bool SkipWorkTree,
    bool IntentToAdd);
