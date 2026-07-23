using ExpressThat.LovelyGit.Services.Git.CommitGraph;
using ExpressThat.LovelyGit.Services.Git.CommitGraph.Models;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Refs;

namespace LovelyGit.Tests.Git.CommitGraph;

public sealed class RepositoryRefsServiceTests
{
    private static readonly RepositoryTemplate<string> TagLimitTemplate = new(
        "lovelygit-refs-tag-limit-template-",
        directory =>
        {
            var head = InitializedRepositoryTemplate.CopyInto(directory);
            PackedRefFixture.AddBranchRemoteTagSets(
                directory.FullName,
                head,
                GitRefReader.DefaultTagLimit + 1);
            return head;
        });

    [Fact]
    public async Task ReadAsync_ReportsWhenTheTagSetReachesItsBound()
    {
        var (directory, _) = TagLimitTemplate.CreateCopy("lovelygit-refs-tag-limit-");
        try
        {
            var response = await RepositoryRefsService.ReadAsync(
                directory.FullName,
                CancellationToken.None);

            Assert.Equal(GitRefReader.DefaultTagLimit, response.TagLimit);
            Assert.True(response.IsTagLimitReached);
            Assert.Equal(
                GitRefReader.DefaultTagLimit,
                response.Refs.Count(reference => reference.Kind == CommitRefKind.Tag));
        }
        finally
        {
            RepositoryTemplateLifetime.DeleteDirectory(directory);
        }
    }
}
