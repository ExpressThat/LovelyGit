using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

namespace ExpressThat.LovelyGit.Services.Git.WorkingTree;

internal interface IGitMaintenanceScheduler
{
    void Schedule(GitRepositoryPaths paths, ResolveSavedCheckout resolve);
}
