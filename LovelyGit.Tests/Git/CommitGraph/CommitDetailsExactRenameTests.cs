using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.CommitGraph;
using ExpressThat.LovelyGit.Services.Git.CommitGraph.Models;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using LovelyGit.Tests.Git.WorkingTree;

namespace LovelyGit.Tests.Git.CommitGraph;

public sealed class CommitDetailsExactRenameTests
{
    [Fact]
    public async Task CommitDetails_ReportsOneRenameAndDiffsTheOriginalPath()
    {
        using var directory = TemporaryDirectory.Create("lovelygit-exact-rename-");
        InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(directory.Path));
        var oldPath = "legacy/an-exceptionally-long-source-name.txt";
        var newPath = "src/renamed-日本語-destination.txt";
        Directory.CreateDirectory(Path.Combine(directory.Path, "legacy"));
        File.WriteAllText(Path.Combine(directory.Path, oldPath), "unchanged content\n");
        await Run(directory.Path, ["add", oldPath]);
        await Run(directory.Path, ["commit", "-m", "Add source"]);
        Directory.CreateDirectory(Path.Combine(directory.Path, "src"));
        await Run(directory.Path, ["mv", oldPath, newPath]);
        await Run(directory.Path, ["commit", "-m", "Rename source"]);
        var commitId = GitObjectId.Parse(
            (await Run(directory.Path, ["rev-parse", "HEAD"])).StandardOutput.Trim());
        var service = new CommitDetailsService(
            static (_, _, _) => Task.FromResult<CommitDetailsResponse?>(null),
            static (_, _, _, _) => Task.CompletedTask,
            true);

        var details = await service.GetCommitDetailsAsync(
            Guid.NewGuid(),
            directory.Path,
            commitId,
            CancellationToken.None);

        var renamed = Assert.Single(details.ChangedFiles);
        Assert.Equal("Renamed", renamed.Status);
        Assert.Equal(oldPath, renamed.OldPath);
        Assert.Equal(newPath, renamed.Path);
        Assert.Equal((0u, 0u), (renamed.Additions, renamed.Deletions));

        using var diffs = new CommitFileDiffService(null!);
        var diff = await diffs.GetCommitFileDiffAsync(
            Guid.NewGuid(),
            directory.Path,
            commitId.ToString(),
            0,
            newPath,
            oldPath,
            CommitDiffViewMode.Combined,
            false,
            CancellationToken.None);
        Assert.Equal("Renamed", diff.Status);
        Assert.False(diff.HasDifferences);
    }

    private static Task<CliWrap.Buffered.BufferedCommandResult> Run(
        string path,
        IReadOnlyList<string> arguments) =>
        new GitCliService().ExecuteBufferedAsync(arguments, path);
}
