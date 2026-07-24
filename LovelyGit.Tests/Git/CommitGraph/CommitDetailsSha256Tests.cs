using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.CommitGraph;
using ExpressThat.LovelyGit.Services.Git.CommitGraph.Models;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

namespace LovelyGit.Tests.Git.CommitGraph;

public sealed class CommitDetailsSha256Tests
{
    private static readonly RepositoryTemplate<FixtureState> Template = new(
        "lovelygit-sha256-details-template-",
        InitializeTemplate);

    [Fact]
    public async Task DetailsAndDiffs_SupportSha256RootAndMergeCommits()
    {
        var (directory, state) = Template.CreateCopy("lovelygit-sha256-details-");
        try
        {
            var details = new CommitDetailsService(
                static (_, _, _) => Task.FromResult<CommitDetailsResponse?>(null),
                static (_, _, _, _) => Task.CompletedTask,
                true);
            var repositoryId = Guid.NewGuid();

            var root = await details.GetCommitDetailsAsync(
                repositoryId,
                directory.FullName,
                state.Root,
                CancellationToken.None);
            var firstParent = await details.GetCommitDetailsAsync(
                repositoryId,
                directory.FullName,
                state.Merge,
                0,
                CancellationToken.None);
            var secondParent = await details.GetCommitDetailsAsync(
                repositoryId,
                directory.FullName,
                state.Merge,
                1,
                CancellationToken.None);

            Assert.Equal(64, root.Hash.Length);
            Assert.Equal("root.txt", Assert.Single(root.ChangedFiles).Path);
            Assert.All(firstParent.Parents, parent => Assert.Equal(64, parent.Length));
            Assert.Equal("feature.txt", Assert.Single(firstParent.ChangedFiles).Path);
            Assert.Equal("main.txt", Assert.Single(secondParent.ChangedFiles).Path);

            using var diffs = new CommitFileDiffService(null!);
            var rootDiff = await diffs.GetCommitFileDiffAsync(
                repositoryId,
                directory.FullName,
                state.Root.ToString(),
                0,
                "root.txt",
                CommitDiffViewMode.Combined,
                false,
                CancellationToken.None);
            var mergeDiff = await diffs.GetCommitFileDiffAsync(
                repositoryId,
                directory.FullName,
                state.Merge.ToString(),
                0,
                "feature.txt",
                CommitDiffViewMode.Combined,
                false,
                CancellationToken.None);

            Assert.Contains(rootDiff.Lines, line => line.Text == "root");
            Assert.Contains(mergeDiff.Lines, line => line.Text == "feature");
        }
        finally
        {
            RepositoryTemplateLifetime.DeleteDirectory(directory);
        }
    }

    private static FixtureState InitializeTemplate(DirectoryInfo directory)
    {
        var git = new GitCliService();
        Run(git, directory, ["init", "--object-format=sha256", "--initial-branch", "main"]);
        File.AppendAllText(
            Path.Combine(directory.FullName, ".git", "config"),
            "\n[user]\n\tname = SHA-256 Test\n\temail = sha256@example.invalid\n" +
            "[core]\n\tautocrlf = false\n");
        WriteCommit(git, directory, "root.txt", "root\n", "Root");
        var root = Parse(Run(git, directory, ["rev-parse", "HEAD"]));

        Run(git, directory, ["switch", "-c", "feature"]);
        WriteCommit(git, directory, "feature.txt", "feature\n", "Feature");
        Run(git, directory, ["switch", "main"]);
        WriteCommit(git, directory, "main.txt", "main\n", "Main");
        Run(git, directory, ["merge", "--no-ff", "feature", "-m", "Merge feature"]);
        var merge = Parse(Run(git, directory, ["rev-parse", "HEAD"]));
        return new FixtureState(root, merge);
    }

    private static void WriteCommit(
        GitCliService git,
        DirectoryInfo directory,
        string path,
        string content,
        string message)
    {
        File.WriteAllText(Path.Combine(directory.FullName, path), content);
        Run(git, directory, ["add", path]);
        Run(git, directory, ["commit", "-m", message]);
    }

    private static GitObjectId Parse(CliWrap.Buffered.BufferedCommandResult result) =>
        GitObjectId.Parse(result.StandardOutput.Trim());

    private static CliWrap.Buffered.BufferedCommandResult Run(
        GitCliService git,
        DirectoryInfo directory,
        IReadOnlyList<string> arguments) =>
        git.ExecuteBufferedAsync(arguments, directory.FullName).GetAwaiter().GetResult();

    private sealed record FixtureState(GitObjectId Root, GitObjectId Merge);
}
