using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Operations;
using ExpressThat.LovelyGit.Services.Git.Rebase;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.Rebase;
using LovelyGit.Tests.Git.Branches;

namespace LovelyGit.Tests.Git.Rebase;

[Collection(GitShellIntegrationCollection.Name)]
public sealed class GitInteractiveRebaseServiceTests
{
    [Fact]
    public async Task StartAsync_ReordersRewordsAndDropsCommits()
    {
        using var repository = InteractiveRebaseFixture.Create();
        var original = repository.ReadDefaultBranchHead();
        var current = await ReadPlanAsync(repository);
        var plan = new[]
        {
            Item(current.Commits[2], InteractiveRebaseAction.Pick),
            Item(current.Commits[0], InteractiveRebaseAction.Reword, "Commit A rewritten"),
            Item(current.Commits[1], InteractiveRebaseAction.Drop),
        };

        var outcome = await CreateService(repository).StartAsync(
            TestCheckout.At(repository.Path), repository.HeadCommitHash, plan, CancellationToken.None);

        Assert.True(outcome.IsCompleted);
        Assert.NotEqual(original, repository.ReadDefaultBranchHead());
        AssertTemporaryPlanRemoved(repository);
        Assert.Equal(
            ["Commit A rewritten", "Commit C", "Initial"],
            await SubjectsAsync(repository));
        Assert.False(File.Exists(Path.Combine(repository.Path, "b.txt")));
    }

    [Fact]
    public async Task StartAsync_SquashesAndFixesUpCommits()
    {
        using var repository = InteractiveRebaseFixture.Create();
        var original = repository.ReadDefaultBranchHead();
        var current = await ReadPlanAsync(repository);
        var plan = new[]
        {
            Item(current.Commits[0], InteractiveRebaseAction.Pick),
            Item(current.Commits[1], InteractiveRebaseAction.Squash),
            Item(current.Commits[2], InteractiveRebaseAction.Fixup),
        };

        var outcome = await CreateService(repository).StartAsync(
            TestCheckout.At(repository.Path), repository.HeadCommitHash, plan, CancellationToken.None);

        Assert.True(outcome.IsCompleted);
        Assert.NotEqual(original, repository.ReadDefaultBranchHead());
        AssertTemporaryPlanRemoved(repository);
        var subjects = await SubjectsAsync(repository);
        Assert.Equal(2, subjects.Count);
        Assert.Equal("Commit A", subjects[0]);
        Assert.All(["a.txt", "b.txt", "c.txt"], path =>
            Assert.True(File.Exists(Path.Combine(repository.Path, path))));
    }

    [Fact]
    public async Task StartAsync_ConflictPausesAndAbortRestoresExactRepositoryForRetry()
    {
        using var repository = InteractiveRebaseFixture.Create(conflict: true);
        var baseHash = repository.HeadCommitHash;
        var originalHead = repository.ReadDefaultBranchHead();
        var originalStatus = await RunAsync(repository, "status", "--porcelain");
        var current = await NativeInteractiveRebasePlanReader.ReadAsync(
            repository.Path, baseHash, CancellationToken.None);
        var plan = new[]
        {
            Item(current.Commits[1], InteractiveRebaseAction.Pick),
            Item(current.Commits[0], InteractiveRebaseAction.Pick),
        };
        var operations = new GitOperationService(repository.GitCliService);
        var service = new GitInteractiveRebaseService(operations);
        var repositoryOperations = new GitRepositoryOperationService(operations);

        try
        {
            var paused = await service.StartAsync(
                TestCheckout.At(repository.Path), baseHash, plan, CancellationToken.None);

            Assert.False(paused.IsCompleted);
            Assert.Equal(GitRepositoryOperationKind.Rebase, paused.Operation);
            Assert.Contains("resolve and stage", paused.Message, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("<<<<<<<", await File.ReadAllTextAsync(
                Path.Combine(repository.Path, "conflict.txt")));
            AssertTemporaryPlanRetained(repository);

            await repositoryOperations.AbortAsync(
                TestCheckout.At(repository.Path),
                GitRepositoryOperationKind.Rebase,
                await TestCheckout.ReviewIdAsync(repository.Path),
                CancellationToken.None);
            await AssertRepositoryRestoredAsync(
                repository, originalHead, originalStatus);

            var retry = await service.StartAsync(
                TestCheckout.At(repository.Path), baseHash, plan, CancellationToken.None);
            Assert.Equal(GitRepositoryOperationKind.Rebase, retry.Operation);
        }
        finally
        {
            if (await repositoryOperations.GetOperationAsync(
                repository.Path, CancellationToken.None) == GitRepositoryOperationKind.Rebase)
            {
                await repositoryOperations.AbortAsync(
                    TestCheckout.At(repository.Path),
                    GitRepositoryOperationKind.Rebase,
                    await TestCheckout.ReviewIdAsync(repository.Path),
                    CancellationToken.None);
            }
        }

        await AssertRepositoryRestoredAsync(repository, originalHead, originalStatus);
    }

    private static GitInteractiveRebaseService CreateService(TemporaryGitRepository repository) =>
        new(new GitOperationService(repository.GitCliService));

    private static InteractiveRebasePlanItem Item(
        InteractiveRebaseCommit commit,
        InteractiveRebaseAction action,
        string? message = null) => new() { Hash = commit.Hash, Action = action, Message = message };

    private static Task<InteractiveRebasePlanResponse> ReadPlanAsync(TemporaryGitRepository repository) =>
        NativeInteractiveRebasePlanReader.ReadAsync(
            repository.Path, repository.HeadCommitHash, CancellationToken.None);

    private static async Task<IReadOnlyList<string>> SubjectsAsync(TemporaryGitRepository repository)
    {
        var output = await RunAsync(repository, "log", "--format=%s");
        return output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    private static void AssertTemporaryPlanRemoved(TemporaryGitRepository repository) =>
        Assert.False(Directory.Exists(Path.Combine(repository.Path, ".git", "lovelygit", "rebase")));

    private static void AssertTemporaryPlanRetained(TemporaryGitRepository repository) =>
        Assert.True(Directory.Exists(Path.Combine(repository.Path, ".git", "lovelygit", "rebase")));

    private static async Task AssertRepositoryRestoredAsync(
        TemporaryGitRepository repository,
        string expectedHead,
        string expectedStatus)
    {
        Assert.Equal(expectedHead, repository.ReadDefaultBranchHead());
        Assert.Equal(expectedStatus, await RunAsync(repository, "status", "--porcelain"));
        Assert.Equal("incoming\n", await File.ReadAllTextAsync(
            Path.Combine(repository.Path, "conflict.txt")));
        AssertTemporaryPlanRemoved(repository);
    }

    private static async Task<string> RunAsync(TemporaryGitRepository repository, params string[] arguments)
    {
        var result = await repository.GitCliService.ExecuteBufferedAsync(
            arguments, repository.Path, cancellationToken: CancellationToken.None);
        return result.StandardOutput;
    }
}
