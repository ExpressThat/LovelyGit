using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Operations;

namespace LovelyGit.Tests.Git;

internal static class TestCheckout
{
    // Only for service tests that own the checkout for the entire test lifetime.
    internal static ResolveSavedCheckout At(string root) =>
        token => new ValueTask<GitRepositoryPaths>(GitRepositoryDiscovery.ResolveRepositoryPathsAsync(root, token));

    internal static async Task<string> ReviewIdAsync(string root)
    {
        var review = await GitOperationReview.ReadAsync(root, default);
        Assert.NotNull(review);
        return review.Value.Id;
    }
}
