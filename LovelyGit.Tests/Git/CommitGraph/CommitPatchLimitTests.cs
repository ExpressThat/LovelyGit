using ExpressThat.LovelyGit.Services.Git.CommitGraph;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using LovelyGit.Tests.Git.Branches;

namespace LovelyGit.Tests.Git.CommitGraph;

public sealed class CommitPatchLimitTests
{
    [Fact]
    public async Task OversizedSingleFile_ReturnsOnlyTruncationMetadata()
    {
        using var repository = TemporaryGitRepository.Create();
        var first = await GitFastImportSnapshotSeeder.SeedCommitAsync(
            repository.Path,
            "refs/heads/master",
            repository.HeadCommitHash,
            "Add large file",
            [new GitTestFile("large.txt", new string('a', 2_100_000))]);
        var commit = await GitFastImportSnapshotSeeder.SeedCommitAsync(
            repository.Path,
            "refs/heads/master",
            first,
            "Replace large file",
            [new GitTestFile("large.txt", new string('b', 2_100_000))]);

        var response = await new CommitPatchService().GetCommitPatchAsync(
            repository.Path, GitObjectId.Parse(commit), CancellationToken.None);

        Assert.True(response.IsTruncated);
        Assert.Empty(response.Patch);
    }

    [Fact]
    public async Task TooManyChangedFiles_SkipsUnusablePartialPatch()
    {
        using var repository = TemporaryGitRepository.Create();
        var files = Enumerable.Range(0, 201)
            .Select(index => new GitTestFile($"file-{index:D3}.txt", $"file {index}\n"))
            .ToArray();
        var commit = await GitFastImportSnapshotSeeder.SeedCommitAsync(
            repository.Path,
            "refs/heads/master",
            repository.HeadCommitHash,
            "Add too many files",
            files);

        var response = await new CommitPatchService().GetCommitPatchAsync(
            repository.Path, GitObjectId.Parse(commit), CancellationToken.None);

        Assert.True(response.IsTruncated);
        Assert.Empty(response.Patch);
    }
}
