using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.CommitGraph.Models;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using LovelyGit.Tests.Git.Branches;

namespace LovelyGit.Tests.Git.WorkingTree;

public sealed class ConflictResolutionLinkedWorktreeTests
{
    [Fact]
    public async Task ExternalMergeTool_UsesTheLinkedWorktreeConflictIndex()
    {
        using var repository = TemporaryGitRepository.Create();
        var linkedPath = repository.Path + "-linked-tool";
        try
        {
            await CreateLinkedConflictAsync(repository, linkedPath);
            var runner = new StubMergeToolRunner(async (snapshot, git, path, cancellationToken) =>
            {
                await File.WriteAllTextAsync(
                    Path.Combine(snapshot.WorkTreeDirectory, path), "resolved\n", cancellationToken);
                await repository.GitCliService.CreateCommand(
                    ["add", "--", path], snapshot.WorkTreeDirectory,
                    environmentVariables: snapshot.EnvironmentForGit(git)).ExecuteAsync(cancellationToken);
                return new ConflictMergeToolResult(0, string.Empty, string.Empty);
            });

            await new ConflictExternalMergeToolService(runner, repository.GitCliService).OpenAsync(
                TestCheckout.At(linkedPath), "shared.txt", CancellationToken.None);

            var unmerged = await repository.GitCliService.ExecuteBufferedAsync(
                ["ls-files", "--unmerged"], linkedPath);
            Assert.Equal(string.Empty, unmerged.StandardOutput);
            Assert.Equal("resolved\n", await File.ReadAllTextAsync(
                Path.Combine(linkedPath, "shared.txt")));
        }
        finally
        {
            await RemoveLinkedWorktreeAsync(repository, linkedPath);
        }
    }

    [Fact]
    public async Task ReadAsync_UsesTheLinkedWorktreeConflictIndex()
    {
        using var repository = TemporaryGitRepository.Create();
        var linkedPath = repository.Path + "-linked-conflict";
        try
        {
            await CreateLinkedConflictAsync(repository, linkedPath);

            var response = await new ConflictResolutionService(
                    new WorkingTreeIndexService(repository.GitCliService))
                .ReadAsync(
                    linkedPath,
                    "shared.txt",
                    CommitDiffViewMode.SideBySide,
                    ignoreWhitespace: false,
                    CancellationToken.None);

            Assert.Equal("base\n", response.Base.Text);
            Assert.Equal("current\n", response.Ours.Text);
            Assert.Equal("incoming\n", response.Theirs.Text);
            Assert.Equal("current", response.CurrentSource.RefName);
            Assert.Equal("incoming", response.IncomingSource.RefName);
        }
        finally
        {
            await RemoveLinkedWorktreeAsync(repository, linkedPath);
        }
    }

    private static async Task CreateLinkedConflictAsync(
        TemporaryGitRepository repository,
        string linkedPath)
    {
        await GitFastImportSnapshotSeeder.SeedDivergentFileBranchesAsync(
            repository.Path,
            repository.HeadCommitHash,
            "shared.txt",
            "base\n",
            "current\n",
            "incoming\n");
        await RunAsync(repository, repository.Path, "worktree", "add", linkedPath, "current");
        var merge = await repository.GitCliService.ExecuteBufferedAsync(
            ["merge", "incoming"], linkedPath, validateExitCode: false,
            cancellationToken: CancellationToken.None);
        Assert.NotEqual(0, merge.ExitCode);
    }

    private static async Task RemoveLinkedWorktreeAsync(
        TemporaryGitRepository repository,
        string linkedPath)
    {
        if (!Directory.Exists(linkedPath)) return;
        _ = await repository.GitCliService.ExecuteBufferedAsync(
            ["worktree", "remove", "--force", linkedPath], repository.Path,
            validateExitCode: false, cancellationToken: CancellationToken.None);
        if (Directory.Exists(linkedPath))
        {
            TemporaryGitDirectory.Delete(new DirectoryInfo(linkedPath));
        }
    }

    private static async Task RunAsync(
        TemporaryGitRepository repository,
        string path,
        params string[] arguments) =>
        _ = await repository.GitCliService.ExecuteBufferedAsync(
            arguments, path, cancellationToken: CancellationToken.None);

    private sealed class StubMergeToolRunner(
        Func<ConflictToolSnapshot, string, string, CancellationToken, Task<ConflictMergeToolResult>> run)
        : IConflictMergeToolRunner
    {
        public Task<ConflictMergeToolResult> RunAsync(
            ConflictToolSnapshot snapshot,
            string gitDirectory,
            string path,
            CancellationToken cancellationToken) => run(snapshot, gitDirectory, path, cancellationToken);
    }
}
