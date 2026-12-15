using ExpressThat.LovelyGit.Services.Git.Bisect;
using ExpressThat.LovelyGit.Services.Git.Cli;

namespace LovelyGit.Tests.Git.Bisect;

public sealed class BisectSessionIdentityTests
{
    [Theory]
    [InlineData("BISECT_EXPECTED_REV")]
    [InlineData("BISECT_TERMS")]
    [InlineData("BISECT_NAMES")]
    [InlineData("BISECT_FIRST_PARENT")]
    [InlineData("skip")]
    [InlineData("branch")]
    [InlineData("log newline")]
    [InlineData("log bytes")]
    public async Task ChangedControlDataInvalidatesReviewEvenAtTheSameCandidate(string change)
    {
        using var repository = BisectRepository.Create();
        var git = Path.Combine(repository.Path, ".git");
        var first = repository.Commits[0];
        var tip = repository.Commits[^1];
        var start = Path.Combine(git, "BISECT_START");
        var log = Path.Combine(git, "BISECT_LOG");
        File.WriteAllText(start, "main\n");
        File.WriteAllBytes(log, [0x23, 0x20, 0xfe, 0x0a]);
        var reader = new NativeGitBisectStateReader();
        var before = await reader.ReadAsync(repository.Path, default);
        switch (change)
        {
            case "skip":
                var refs = Directory.CreateDirectory(Path.Combine(git, "refs", "bisect"));
                File.WriteAllText(Path.Combine(refs.FullName, $"skip-{first}"), first);
                break;
            case "branch":
                File.WriteAllText(Path.Combine(git, "refs", "heads", "other"), tip);
                File.WriteAllText(Path.Combine(git, "HEAD"), "ref: refs/heads/other\n");
                break;
            case "log newline":
                File.WriteAllBytes(log, [0x23, 0x20, 0xfe, 0x0d, 0x0a]);
                break;
            case "log bytes":
                File.WriteAllBytes(log, [0x23, 0x20, 0xff, 0x0a]);
                break;
            default:
                File.WriteAllText(Path.Combine(git, change), change switch
                {
                    "BISECT_TERMS" => "new\nold\n",
                    "BISECT_NAMES" => " 'behavior.txt'\n",
                    "BISECT_EXPECTED_REV" => first,
                    _ => "",
                });
                break;
        }
        var expectedLog = File.ReadAllBytes(log);
        var next = await reader.ReadAsync(repository.Path, default);
        Assert.Equal(before.CurrentCommit, next.CurrentCommit);
        Assert.NotEqual(before.StateId, next.StateId);
        Assert.Equal(next.StateId, (await reader.ReadAsync(repository.Path, default)).StateId);
        var service = new GitBisectCommandService(null!, reader);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ExecuteAsync(TestCheckout.At(repository.Path), GitBisectAction.Reset, null, default, before.StateId));
        Assert.Contains("session changed", error.Message);
        Assert.Equal(expectedLog, File.ReadAllBytes(log));
        Assert.Equal("main\n", File.ReadAllText(start));
        Assert.Equal("bad revision 4\n", File.ReadAllText(Path.Combine(repository.Path, "behavior.txt")));
    }

    [Theory]
    [InlineData("MERGE_HEAD")]
    [InlineData("REVERT_HEAD")]
    [InlineData("CHERRY_PICK_HEAD")]
    [InlineData("rebase-merge")]
    [InlineData("rebase-apply")]
    public async Task PendingOperationCannotBeInterruptedByStart(string operation)
    {
        using var repository = BisectRepository.Create();
        var git = Path.Combine(repository.Path, ".git");
        var marker = Path.Combine(git, operation);
        if (operation.StartsWith("rebase", StringComparison.Ordinal)) Directory.CreateDirectory(marker);
        else File.WriteAllText(marker, repository.Commits[1]);
        var service = new GitBisectCommandService(null!, new NativeGitBisectStateReader());
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ExecuteAsync(TestCheckout.At(repository.Path), GitBisectAction.Start, repository.Commits[0], default));
        Assert.Contains("finish", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.True(Path.Exists(marker));
        Assert.False(File.Exists(Path.Combine(git, "BISECT_START")));
        repository.AssertOnMain();
    }
}
