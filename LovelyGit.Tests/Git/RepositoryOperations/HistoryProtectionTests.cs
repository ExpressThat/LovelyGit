using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Operations;
using ExpressThat.LovelyGit.Services.Git.Rebase;

namespace LovelyGit.Tests.Git.RepositoryOperations;

public sealed class HistoryProtectionTests
{
    private static readonly GitRepositoryOperationService NoGit = new((_, _, _, _, _) =>
        throw new Xunit.Sdk.XunitException("Git ran before verification finished."));

    [Fact]
    public async Task StartingAnotherOperationPreservesTheExistingCherryPick()
    {
        using var repo = TestRepository.CreateWithConflictBranches(out var incoming);
        var root = repo.Path;
        var git = Path.Combine(root, ".git");
        var head = await repo.GetHeadHashAsync();
        File.WriteAllText(Path.Combine(git, "CHERRY_PICK_HEAD"), incoming);
        var review = await TestCheckout.ReviewIdAsync(root);
        var index = File.ReadAllBytes(Path.Combine(git, "index"));
        var interactive = new GitInteractiveRebaseService(new GitOperationService(repo.Git));
        var resolve = TestCheckout.At(root);
        Func<Task>[] starts =
        [
            () => NoGit.MergeAsync(resolve, "conflict", default),
            () => NoGit.RebaseAsync(resolve, "conflict", default),
            () => NoGit.CherryPickAsync(resolve, incoming, default),
            () => NoGit.RevertAsync(resolve, head, default),
            () => interactive.StartAsync(resolve, head, [], default),
        ];
        foreach (var start in starts)
        {
            var error = await Assert.ThrowsAsync<InvalidOperationException>(start);
            Assert.Contains("already in progress", error.Message);
            Assert.Equal(review, await TestCheckout.ReviewIdAsync(root));
        }
        Assert.Equal(index, File.ReadAllBytes(Path.Combine(git, "index")));
        Assert.Equal(head, await repo.GetHeadHashAsync());
        Assert.Equal("main", File.ReadAllText(Path.Combine(root, "shared.txt")));
        Assert.False(Directory.Exists(Path.Combine(git, "lovelygit")));
    }

    [Fact]
    public async Task NullCommitSelectionsCannotStartASequence()
    {
        using var repo = TestRepository.Create();
        var head = await repo.GetHeadHashAsync();
        var git = Path.Combine(repo.Path, ".git");
        var index = File.ReadAllBytes(Path.Combine(git, "index"));
        var missing = await Assert.ThrowsAsync<ArgumentException>(() =>
            NoGit.CherryPickAsync(TestCheckout.At(repo.Path), (string[])null!, default));
        Assert.Contains("Select between", missing.Message);
        var invalid = await Assert.ThrowsAsync<ArgumentException>(() =>
            NoGit.RevertAsync(TestCheckout.At(repo.Path), [head, null!], default));
        Assert.Contains("Commit hash", invalid.Message);
        Assert.Equal(index, File.ReadAllBytes(Path.Combine(git, "index")));
        Assert.Equal(head, await repo.GetHeadHashAsync());
        Assert.Null(GitRepositoryOperationStateReader.Read(git));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task MarkerChangeDuringCheckoutCheckInvalidatesContinueAndAbort(bool abort)
    {
        using var repository = TestRepository.Create();
        var root = repository.Path;
        var marker = Path.Combine(root, ".git", "MERGE_HEAD");
        var head = await repository.GetHeadHashAsync();
        File.WriteAllText(marker, head);
        var stamp = File.GetLastWriteTimeUtc(marker);
        var review = await TestCheckout.ReviewIdAsync(root);
        var index = File.ReadAllBytes(Path.Combine(root, ".git", "index"));
        var checks = 0;
        var replacement = new string('f', 40);
        ValueTask<GitRepositoryPaths> Resolve(CancellationToken token)
        {
            if (++checks == 2)
            {
                File.WriteAllText(marker, replacement);
                File.SetLastWriteTimeUtc(marker, stamp);
            }
            return TestCheckout.At(root)(token);
        }

        const GitRepositoryOperationKind merge = GitRepositoryOperationKind.Merge;
        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() => abort
            ? NoGit.AbortAsync(Resolve, merge, review, default)
            : NoGit.ContinueAsync(Resolve, merge, review, default));
        Assert.Contains("operation changed", failure.Message);
        Assert.Equal(replacement, File.ReadAllText(marker));
        Assert.Equal(index, File.ReadAllBytes(Path.Combine(root, ".git", "index")));
        Assert.Equal(head, await repository.GetHeadHashAsync());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task MovedLocalBranchAtLaunchCannotRedirectIntegration(bool merge)
    {
        using var repository = TestRepository.Create();
        var root = repository.Path;
        var head = await repository.GetHeadHashAsync();
        var git = Path.Combine(root, ".git");
        RemoteRepositoryTemplate.WriteRef(git, "refs/heads/topic", head);
        var service = new GitRepositoryOperationService((name, args, directory, _, _) =>
        {
            RemoteRepositoryTemplate.WriteRef(git, "refs/heads/topic", new string('a', 40));
            Assert.Equal(root, directory);
            Assert.Equal(head, args[^1]);
            Assert.Equal(merge ? "merge" : "rebase", args[0]);
            return Task.FromResult(new GitOperationResult(name, directory, args,
                "", "fatal: rejected by hook", 1, default, default, null));
        });
        var failure = await Assert.ThrowsAsync<GitOperationException>(() => merge
            ? service.MergeAsync(TestCheckout.At(root), "topic", default)
            : service.RebaseAsync(TestCheckout.At(root), "topic", default));
        Assert.Contains("rejected by hook", failure.Message);
        Assert.Equal(head, await repository.GetHeadHashAsync());
        Assert.Equal("base", File.ReadAllText(Path.Combine(root, "shared.txt")));
    }

    [Theory]
    [InlineData("topic~1")]
    [InlineData("refs/heads/main")]
    [InlineData("-i")]
    [InlineData("../topic")]
    public async Task OnlyLocalBranchNamesCanBeIntegrated(string name)
    {
        using var repository = TestRepository.Create();
        var original = await repository.GetHeadHashAsync();
        ResolveSavedCheckout missing = _ => throw new InvalidOperationException("Unexpected discovery");
        var merge = await Assert.ThrowsAsync<ArgumentException>(() => NoGit.MergeAsync(missing, name, default));
        var rebase = await Assert.ThrowsAsync<ArgumentException>(() => NoGit.RebaseAsync(missing, name, default));
        Assert.Contains("Branch name", merge.Message);
        Assert.Equal(merge.Message, rebase.Message);
        Assert.Equal(original, await repository.GetHeadHashAsync());
    }

    [Fact]
    public async Task CancellationBeforeExecutionPreservesThePausedOperation()
    {
        using var repository = TestRepository.Create();
        var root = repository.Path;
        var head = await repository.GetHeadHashAsync();
        var marker = Path.Combine(root, ".git", "MERGE_HEAD");
        File.WriteAllText(marker, head);
        var review = await TestCheckout.ReviewIdAsync(root);
        var service = new GitInteractiveRebaseService(new GitOperationService(repository.Git));
        var token = new CancellationToken(true);
        ResolveSavedCheckout resolve = _ => throw new InvalidOperationException("Unexpected discovery");
        const GitRepositoryOperationKind merge = GitRepositoryOperationKind.Merge;
        Func<Task>[] actions =
        [
            () => NoGit.MergeAsync(resolve, "topic", token),
            () => NoGit.RebaseAsync(resolve, "topic", token),
            () => NoGit.CherryPickAsync(resolve, head, token),
            () => NoGit.RevertAsync(resolve, head, token),
            () => NoGit.ContinueAsync(resolve, merge, review, token),
            () => NoGit.AbortAsync(resolve, merge, review, token),
            () => service.StartAsync(resolve, head, [], token),
        ];
        foreach (var action in actions)
            await Assert.ThrowsAnyAsync<OperationCanceledException>(action);
        Assert.Equal(review, await TestCheckout.ReviewIdAsync(root));
        Assert.Equal(head, await repository.GetHeadHashAsync());
        Assert.False(Directory.Exists(Path.Combine(root, ".git", "lovelygit")));
    }
}
