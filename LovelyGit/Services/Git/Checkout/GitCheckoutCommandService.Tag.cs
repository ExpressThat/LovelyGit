using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Refs;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.Checkout;

namespace ExpressThat.LovelyGit.Services.Git.Checkout;

internal sealed partial class GitCheckoutCommandService
{
    public static async Task<TagCheckoutReview> ReviewTagAsync(
        ResolveSavedCheckout resolve, string tagName, string selectedObjectHash, CancellationToken token)
    {
        var (_, review) = await ReadTagAsync(
            resolve, tagName, selectedObjectHash, preview: true, token).ConfigureAwait(false);
        return review;
    }

    public async Task CheckoutTagAsync(
        ResolveSavedCheckout resolve, string tagName, string expectedCommitHash, CancellationToken token)
    {
        var (paths, review) = await ReadTagAsync(
            resolve, tagName, expectedCommitHash, preview: false, token).ConfigureAwait(false);
        // Another ref update between validation and process launch cannot redirect Git.
        await SwitchAsync(paths, "Check out tag", ["switch", "--quiet", "--detach", review.CommitHash], token)
            .ConfigureAwait(false);
    }

    private static async Task<(GitRepositoryPaths Paths, TagCheckoutReview Review)> ReadTagAsync(
        ResolveSavedCheckout resolve, string tagName, string hash, bool preview, CancellationToken token)
    {
        var name = NormalizeTagName(tagName);
        if (!GitObjectId.TryParse(hash, out var expected))
            throw new ArgumentException("Refresh the repository and review the tag's commit before checking out.");
        token.ThrowIfCancellationRequested();
        var paths = await resolve(token).ConfigureAwait(false);
        var format = await GitRepositoryDiscovery.ReadObjectFormatAsync(paths.GitDirectory, token).ConfigureAwait(false);
        var target = await GitHeadReader.ResolveRefAsync(paths.GitDirectory, "refs/tags/" + name, format, token)
            .ConfigureAwait(false);
        if (target == null)
            throw new InvalidOperationException($"Tag '{name}' is unavailable. Refresh the repository and select a tag again.");

        GitObjectId commit;
        var subject = string.Empty;
        using (var objects = new GitObjectStore(paths.GitDirectory, format))
        {
            commit = await LovelyGitRepository.ResolveTagCommitTargetAsync(objects, format, target.Value, token)
                .ConfigureAwait(false) ?? throw new InvalidOperationException($"Tag '{name}' does not point to a commit.");
            // The sidebar can select an annotation object. Graph rows select its
            // commit. Only a reviewed commit is accepted for the actual switch.
            if (expected != commit && !(preview && expected == target))
                throw new InvalidOperationException($"Tag '{name}' moved. Close this dialog and review the new commit.");
            if (preview)
            {
                var data = await objects.ReadObjectAsync(commit, token).ConfigureAwait(false);
                subject = GitObjectParsers.ParseCommit(commit, data.Data).Subject;
            }
        }

        await resolve.RecheckAsync(paths, token).ConfigureAwait(false);
        return (paths, new TagCheckoutReview { CommitHash = commit.Value, Subject = subject });
    }
}
