using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

namespace LovelyGit.Tests.Git;

internal static class TestCheckout
{
    // Only for service tests that own the checkout for the entire test lifetime.
    internal static ResolveSavedCheckout At(string root) =>
        token => new ValueTask<GitRepositoryPaths>(GitRepositoryDiscovery.ResolveRepositoryPathsAsync(root, token));
}
