using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.WorkingTree;

namespace LovelyGit.Tests.Git.Cli;

public sealed class RemoteDestinationRaceTests
{
    [Theory]
    [InlineData("named")]
    [InlineData("implicit")]
    [InlineData("worktree")]
    public async Task ChangedUrlDuringVerificationCannotReceiveAPendingPush(string mode)
    {
        using var repo = TemporaryRemoteGitRepository.CreateForRefTransfers();
        var root = repo.ClonePath;
        var git = Path.Combine(root, ".git");
        var config = Path.Combine(git, "config");
        if (mode == "worktree")
        {
            File.AppendAllText(config, "\n[extensions]\n\tworktreeConfig = true\n");
            config = Path.Combine(git, "config.worktree");
            File.WriteAllText(config, "[remote \"origin\"]\n\tpushurl = first.git\n");
        }
        else
        {
            File.AppendAllText(config, "\n[remote \"origin\"]\n\tpushurl = first.git\n");
        }
        var before = File.ReadAllText(config);
        var stamp = File.GetLastWriteTimeUtc(config);
        var changed = before.Replace("first.git", "other.git", StringComparison.Ordinal);
        var calls = 0;
        var sent = new List<string>();
        var service = new GitRemoteCommandService((directory, _, _) =>
        {
            sent.Add(directory);
            return Task.CompletedTask;
        }, (_, _) => Task.FromResult("remote.origin.url\nfirst.git\0"));
        ValueTask<GitRepositoryPaths> Resolve(CancellationToken token)
        {
            if (++calls == 2)
            {
                File.WriteAllText(config, changed);
                File.SetLastWriteTimeUtc(config, stamp);
            }
            return TestCheckout.At(root)(token);
        }

        Task Push() => service.PushAsync(Resolve, GitPushMode.ForceWithLease, mode == "named" ? "origin" : null, default);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(Push);
        Assert.Contains("configuration changed", error.Message);
        Assert.DoesNotContain("other.git", error.Message);
        Assert.Equal(changed, File.ReadAllText(config));
        Assert.Empty(sent);
        File.WriteAllText(config, before);
        await Push();
        Assert.Equal(root, Assert.Single(sent));
    }

    [Fact]
    public async Task CancellationWhileResolvingDefaultsDoesNotStartTheTransfer()
    {
        using var repo = TemporaryRemoteGitRepository.CreateForRefTransfers();
        using var cancel = new CancellationTokenSource();
        var original = repo.Head(repo.BarePath);
        var transfers = 0;
        var service = new GitRemoteCommandService((_, _, _) =>
        {
            transfers++;
            return Task.CompletedTask;
        }, (_, _) =>
        {
            cancel.Cancel();
            return Task.FromResult("remote.origin.url\nlocal.git\0");
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            service.PushAsync(TestCheckout.At(repo.ClonePath), GitPushMode.Normal, null, cancel.Token));
        Assert.Equal(0, transfers);
        Assert.Equal(original, repo.Head(repo.BarePath));
    }

    [Fact]
    public async Task ChangingBranchesDuringDefaultSelectionRejectsThePull()
    {
        using var repo = TemporaryRemoteGitRepository.CreateForRefTransfers();
        var root = repo.ClonePath;
        var git = Path.Combine(root, ".git");
        var head = repo.Head(root);
        RemoteRepositoryTemplate.WriteRef(git, "refs/heads/other", head);
        var service = new GitRemoteCommandService((_, _, _) => throw new Xunit.Sdk.XunitException("Started pull"),
            (_, _) =>
            {
                File.WriteAllText(Path.Combine(git, "HEAD"), "ref: refs/heads/other\n");
                return Task.FromResult("remote.origin.url\nlocal.git\0");
            });

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => service.PullAsync(
            TestCheckout.At(root), GitPullMode.Rebase, null, default));
        Assert.Contains("branch changed", error.Message);
        Assert.Equal("ref: refs/heads/other", File.ReadAllText(Path.Combine(git, "HEAD")).Trim());
        Assert.False(File.Exists(Path.Combine(git, "FETCH_HEAD")));
        Assert.Equal(head, repo.Head(root));
    }
}
