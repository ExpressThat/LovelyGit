using ExpressThat.LovelyGit.Services.Git.Cli;
using LovelyGit.Tests.Git.Branches;

namespace LovelyGit.Tests.Git;

public sealed class PackedRefFixtureTests
{
    [Theory]
    [InlineData(20, 10)]
    [InlineData(1_500, 500)]
    public async Task MixedRefsRemainVisibleToGitAndPreserveExistingHead(
        int branchCount,
        int refsPerKind)
    {
        var directory = Directory.CreateTempSubdirectory("lovelygit-packed-ref-fixture-");
        try
        {
            var head = InitializedRepositoryTemplate.CopyInto(directory, "master");
            var git = new GitCliService();

            PackedRefFixture.AddBranches(directory.FullName, head, branchCount);
            PackedRefFixture.AddBranchRemoteTagSets(directory.FullName, head, refsPerKind);

            var refs = (await git.ExecuteBufferedAsync(
                ["show-ref"], directory.FullName)).StandardOutput;
            Assert.Contains($"{head} refs/heads/master", refs);
            Assert.Contains($"{head} refs/heads/perf/branch-0000", refs);
            Assert.Contains($"{head} refs/heads/perf/branch-0019", refs);
            Assert.Contains($"{head} refs/heads/perf/branch-{branchCount - 1:D4}", refs);
            Assert.Contains($"{head} refs/remotes/origin/branch-9", refs);
            Assert.Contains($"{head} refs/tags/tag-9", refs);
            Assert.Contains($"{head} refs/remotes/origin/branch-{refsPerKind - 1}", refs);
            Assert.Contains($"{head} refs/tags/tag-{refsPerKind - 1}", refs);
            var expectedCount = 1 + branchCount + 3 * refsPerKind;
            Assert.Equal(expectedCount, refs.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);
        }
        finally
        {
            TemporaryGitDirectory.Delete(directory);
        }
    }
}
