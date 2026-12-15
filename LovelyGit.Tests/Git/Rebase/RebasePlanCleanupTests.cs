using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.Rebase;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.Rebase;
using LovelyGit.Tests.Git.WorkingTree;

namespace LovelyGit.Tests.Git.Rebase;

public sealed class RebasePlanCleanupTests
{
    [Fact]
    public void LockedMetadataCannotTurnCompletedGitWorkIntoAFailureAndCleanupCanRetry()
    {
        using var root = TemporaryDirectory.Create("lovelygit-plan-lock-");
        var directory = InteractiveRebaseWorkspace.Create(root.Path, [new() { Action = InteractiveRebaseAction.Reword }]);
        var owner = Assert.Single(Directory.GetFiles(directory));
        var message = Path.Combine(directory, "message-0.txt");
        var unrelated = Path.Combine(directory, "message-1.txt");
        File.WriteAllText(message, "generated");
        File.WriteAllText(unrelated, "unrelated");
        File.WriteAllText(Path.Combine(directory, "todo"), "pick");
        using (File.Open(owner, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            GitInteractiveRebaseService.Cleanup(root.Path);
            Assert.Equal("generated", File.ReadAllText(message));
            Assert.Equal("unrelated", File.ReadAllText(unrelated));
        }

        GitInteractiveRebaseService.Cleanup(root.Path);
        Assert.False(File.Exists(message));
        Assert.False(File.Exists(owner));
        Assert.False(File.Exists(Path.Combine(directory, "todo")));
        Assert.Equal("unrelated", File.ReadAllText(unrelated));
    }

    [Fact]
    public async Task MissingOrUnknownPlanStepsAreRejectedBeforeCreatingFiles()
    {
        using var repo = InteractiveRebaseFixture.Create();
        var original = repo.ReadDefaultBranchHead();
        var current = await NativeInteractiveRebasePlanReader.ReadAsync(repo.Path, repo.HeadCommitHash, default);
        var service = new GitInteractiveRebaseService(new GitOperationService(repo.GitCliService),
            _ => throw new InvalidOperationException("Unexpected editor invocation"));
        var plan = current.Commits.Select(commit => new InteractiveRebasePlanItem { Hash = commit.Hash }).ToArray();
        plan[0] = plan[0] with { Action = (InteractiveRebaseAction)999 };
        async Task Rejected(InteractiveRebasePlanItem[] steps)
        {
            var error = await Assert.ThrowsAsync<ArgumentException>(() => service.StartAsync(
                TestCheckout.At(repo.Path), repo.HeadCommitHash, steps, default));
            Assert.Contains("rebase plan", error.Message);
            Assert.False(Directory.Exists(Path.Combine(repo.Path, ".git", "lovelygit", "rebase")));
            Assert.Equal(original, repo.ReadDefaultBranchHead());
        }
        await Rejected(plan);
        plan[0] = null!;
        await Rejected(plan);
        await Rejected(null!);
    }

    [Fact]
    public void RecoveryDoesNotRemoveUnownedPlansEvenWhenTheyLookLikeGeneratedFolders()
    {
        using var folder = TemporaryDirectory.Create("lovelygit-rebase-cleanup-");
        var root = Path.Combine(folder.Path, "lovelygit", "rebase");
        var unknown = Path.Combine(root, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(unknown);
        File.WriteAllText(Path.Combine(unknown, "todo"), "notes");
        File.WriteAllText(Path.Combine(unknown, "message-0.txt"), "unsent");
        File.WriteAllText(Path.Combine(root, "draft"), "keep");

        GitInteractiveRebaseService.Cleanup(folder.Path);

        Assert.Equal("notes", File.ReadAllText(Path.Combine(unknown, "todo")));
        Assert.Equal("unsent", File.ReadAllText(Path.Combine(unknown, "message-0.txt")));
        Assert.Equal("keep", File.ReadAllText(Path.Combine(root, "draft")));
    }

    [Fact]
    public async Task EditorFailureRemovesOnlyTheGeneratedFilesAndPreservesTheCheckout()
    {
        using var repo = InteractiveRebaseFixture.Create();
        var original = repo.ReadDefaultBranchHead();
        var current = await NativeInteractiveRebasePlanReader.ReadAsync(repo.Path, repo.HeadCommitHash, default);
        var plan = current.Commits.Select(commit => new InteractiveRebasePlanItem
        {
            Hash = commit.Hash,
            Action = InteractiveRebaseAction.Reword,
            Message = "New subject",
        }).ToArray();
        string? directory = null;
        var service = new GitInteractiveRebaseService(new GitOperationService(repo.GitCliService), todo =>
        {
            directory = Path.GetDirectoryName(todo)!;
            File.WriteAllText(Path.Combine(directory, "notes"), "unsent");
            Directory.CreateDirectory(Path.Combine(directory, "keep"));
            throw new IOException("Editor unavailable");
        });

        var error = await Assert.ThrowsAsync<IOException>(() => service.StartAsync(
            TestCheckout.At(repo.Path), repo.HeadCommitHash, plan, default));
        Assert.Equal("Editor unavailable", error.Message);
        Assert.NotNull(directory);
        Assert.Equal("unsent", File.ReadAllText(Path.Combine(directory, "notes")));
        Assert.True(Directory.Exists(Path.Combine(directory, "keep")));
        Assert.False(File.Exists(Path.Combine(directory, "todo")));
        Assert.Empty(Directory.EnumerateFiles(directory, "message-*.txt"));
        Assert.Equal(original, repo.ReadDefaultBranchHead());
    }
}
