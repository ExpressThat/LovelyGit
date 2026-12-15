using ExpressThat.LovelyGit.Services.Git.Bisect;
using ExpressThat.LovelyGit.Services.Git.Cli;

namespace LovelyGit.Tests.Git.Bisect;

public sealed class BisectHandoffTests
{
    [Theory]
    [InlineData("branch", "HEAD changed")]
    [InlineData("head", "HEAD changed")]
    [InlineData("bisect", "already active")]
    [InlineData("merge", "Finish or abort")]
    [InlineData("unplugged", "offline")]
    [InlineData("cancel", "")]
    public async Task StartRechecksTheOriginalCheckoutAfterLookingUpTheCommit(string change, string expected)
    {
        using var repository = BisectRepository.Create();
        var root = repository.Path;
        var git = Path.Combine(root, ".git");
        var head = Path.Combine(git, "HEAD");
        var original = File.ReadAllText(head);
        var index = File.ReadAllBytes(Path.Combine(git, "index"));
        var start = Path.Combine(git, "BISECT_START");
        var tip = repository.Commits[^1];
        var checks = 0;
        using var cancellation = new CancellationTokenSource();
        ResolveSavedCheckout resolve = token =>
        {
            if (++checks == 2)
            {
                switch (change)
                {
                    case "branch":
                        File.WriteAllText(Path.Combine(git, "refs", "heads", "same"), tip);
                        File.WriteAllText(head, "ref: refs/heads/same");
                        break;
                    case "head":
                        File.WriteAllText(head, repository.Commits[1]);
                        break;
                    case "bisect":
                        File.WriteAllText(start, "external");
                        break;
                    case "merge":
                        File.WriteAllText(Path.Combine(git, "MERGE_HEAD"), tip);
                        break;
                    case "unplugged":
                        throw new InvalidOperationException("offline");
                    case "cancel":
                        cancellation.Cancel();
                        break;
                }
            }
            return TestCheckout.At(root)(token);
        };
        var service = new GitBisectCommandService(null!, new NativeGitBisectStateReader());

        var failure = await Record.ExceptionAsync(() => service.ExecuteAsync(
            resolve, GitBisectAction.Start, repository.Commits[0], cancellation.Token));

        if (change == "cancel") Assert.IsAssignableFrom<OperationCanceledException>(failure);
        else Assert.Contains(expected, Assert.IsType<InvalidOperationException>(failure).Message);
        Assert.Equal(change switch
        {
            "branch" => "ref: refs/heads/same",
            "head" => repository.Commits[1],
            _ => original,
        }, File.ReadAllText(head));
        Assert.Equal(index, File.ReadAllBytes(Path.Combine(git, "index")));
        Assert.Equal(change == "bisect" ? "external" : null, File.Exists(start) ? File.ReadAllText(start) : null);
        Assert.False(File.Exists(Path.Combine(git, "BISECT_LOG")));
        Assert.Equal("bad revision 4\n", File.ReadAllText(Path.Combine(root, "behavior.txt")));
    }

    [Theory]
    [InlineData(GitBisectAction.MarkGood)]
    [InlineData(GitBisectAction.MarkBad)]
    [InlineData(GitBisectAction.Skip)]
    [InlineData(GitBisectAction.Reset)]
    public async Task CandidateMovedWhileCheckingTheSavedTabCannotBeMarkedOrReset(GitBisectAction action)
    {
        using var repository = BisectRepository.Create();
        var git = Path.Combine(repository.Path, ".git");
        var start = Path.Combine(git, "BISECT_START");
        var current = Path.Combine(git, "BISECT_HEAD");
        File.WriteAllText(start, "main");
        File.WriteAllText(current, repository.Commits[1]);
        var reader = new NativeGitBisectStateReader();
        var state = await reader.ReadAsync(repository.Path, default);
        var checks = 0;
        ResolveSavedCheckout resolve = token =>
        {
            if (++checks == 2) File.WriteAllText(current, repository.Commits[2]);
            return TestCheckout.At(repository.Path)(token);
        };
        var service = new GitBisectCommandService(null!, reader);

        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ExecuteAsync(resolve, action, null, default, state.StateId));

        Assert.Contains("session changed", failure.Message);
        Assert.Equal(repository.Commits[2], File.ReadAllText(current));
        Assert.Equal("main", File.ReadAllText(start));
        Assert.False(File.Exists(Path.Combine(git, "BISECT_LOG")));
        repository.AssertOnMain();
    }

    [Theory]
    [InlineData("offline", "Git may have changed")]
    [InlineData("unreadable", "could not be read")]
    [InlineData("reset", "session changed")]
    public async Task FailedVerificationAfterStartWarnsWithoutUndoingExternalChanges(string change, string expected)
    {
        using var repository = BisectRepository.Create();
        var git = Path.Combine(repository.Path, ".git");
        var start = Path.Combine(git, "BISECT_START");
        var log = Path.Combine(git, "BISECT_LOG");
        var changed = false;
        ResolveSavedCheckout resolve = token =>
        {
            if (File.Exists(start) && !changed)
            {
                changed = true;
                if (change == "offline") throw new InvalidOperationException("offline");
                if (change == "unreadable")
                {
                    File.Move(log, log + ".saved");
                    Directory.CreateDirectory(log);
                }
                if (change == "reset") File.Move(start, start + ".saved");
            }
            return TestCheckout.At(repository.Path)(token);
        };
        var service = new GitBisectCommandService(
            new GitOperationService(new GitCliService()), new NativeGitBisectStateReader());

        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ExecuteAsync(resolve, GitBisectAction.Start, repository.Commits[0], default));

        Assert.Contains(expected, failure.Message);
        Assert.Contains("main", File.ReadAllText(change == "reset" ? start + ".saved" : start));
        Assert.True(File.Exists(change == "unreadable" ? log + ".saved" : log));
        Assert.Contains(File.ReadAllText(Path.Combine(git, "HEAD")).Trim(), repository.Commits);
    }
}
