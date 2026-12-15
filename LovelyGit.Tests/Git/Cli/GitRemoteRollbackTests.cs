using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using LovelyGit.Tests.Git.WorkingTree;

namespace LovelyGit.Tests.Git.Cli;

public sealed class GitRemoteRollbackTests
{
    [Fact]
    public async Task GitSectionRemovalKeepsPreexistingTrackingRefsAndUnrelatedConfig()
    {
        using var repository = TemporaryRemoteGitRepository.Create();
        var root = repository.ClonePath;
        var config = Path.Combine(root, ".git", "config");
        var before = File.ReadAllBytes(config);
        repository.WriteRemoteTrackingRef("mirror", "main");
        var refPath = Path.Combine(root, ".git", "refs", "remotes", "mirror", "main");
        var hash = File.ReadAllText(refPath);
        var service = new GitRemoteCommandService((path, args, token) =>
            args is ["remote", "set-url", "--push", ..]
                ? throw new IOException("push rejected")
                : GitRemoteCommandService.ExecuteAsync(repository.GitCliService, path, args, token));
        var error = await Assert.ThrowsAsync<IOException>(() => service.AddAsync(
            token => new ValueTask<GitRepositoryPaths>(GitRepositoryDiscovery.ResolveRepositoryPathsAsync(root, token)),
            "mirror", "target.git", "push.git", default));

        Assert.Equal("push rejected", error.Message);
        Assert.Equal(hash, File.ReadAllText(refPath));
        Assert.Equal(before, File.ReadAllBytes(config));
        Assert.DoesNotContain("mirror", repository.RemoteNames());
    }

    private const string Original = "[core]\n\tbare = false\n";
    private const string Added = "[remote \"mirror\"]\n\turl = target.git\n" +
        "\tfetch = +refs/heads/*:refs/remotes/mirror/*\n";

    [Theory]
    [InlineData("reject")]
    [InlineData("cancel")]
    [InlineData("cleanup fails")]
    [InlineData("url")]
    [InlineData("pushurl")]
    [InlineData("other setting")]
    [InlineData("duplicate section")]
    public async Task FailedPushUrlOnlyUndoesAnUnchangedAddition(string outcome)
    {
        using var root = TemporaryDirectory.Create("lovelygit-remote-cleanup-");
        var git = Directory.CreateDirectory(Path.Combine(root.Path, ".git")).FullName;
        var config = Path.Combine(git, "config");
        File.WriteAllText(config, Original);
        var tracking = Path.Combine(Directory.CreateDirectory(Path.Combine(git, "refs", "remotes", "mirror")).FullName, "main");
        var target = new string('a', 40);
        File.WriteAllText(tracking, target);
        var otherWrite = outcome switch
        {
            "url" => "\turl = other.git\n",
            "pushurl" => "\tpushurl = custom.git\n",
            "other setting" => "\tprune = true\n",
            "duplicate section" => Added,
            _ => "",
        };
        using var cancellation = new CancellationTokenSource();
        var calls = new List<string>();
        var service = new GitRemoteCommandService((path, args, token) =>
        {
            calls.Add(string.Join(" ", args));
            if (calls.Count == 1)
            {
                File.AppendAllText(config, Added);
                return Task.CompletedTask;
            }
            if (calls.Count == 2)
            {
                File.AppendAllText(config, otherWrite);
                if (outcome == "cancel")
                {
                    cancellation.Cancel();
                    token.ThrowIfCancellationRequested();
                }
                throw new IOException("push rejected");
            }
            token.ThrowIfCancellationRequested();
            if (outcome == "cleanup fails") throw new IOException("locked config");
            File.WriteAllText(config, Original);
            return Task.CompletedTask;
        });

        ValueTask<GitRepositoryPaths> Resolve(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            return ValueTask.FromResult(new GitRepositoryPaths(git, git, root.Path));
        }

        var error = await Record.ExceptionAsync(() =>
            service.AddAsync(Resolve, "mirror", "target.git", "push.git", cancellation.Token));
        Assert.NotNull(error);
        Assert.Equal(target, File.ReadAllText(tracking));
        Assert.Equal("remote add mirror target.git", calls[0]);
        Assert.Equal("remote set-url --push mirror push.git", calls[1]);
        if (otherWrite.Length > 0)
        {
            Assert.Equal(2, calls.Count);
            Assert.Contains("Cleanup was skipped", error.Message);
        }
        else
        {
            Assert.Equal(3, calls.Count);
            Assert.Equal("config --local --remove-section remote.mirror", calls[2]);
        }

        if (outcome is "cancel" or "reject")
        {
            Assert.Equal(Original, File.ReadAllText(config));
            if (outcome == "cancel")
                Assert.Equal(cancellation.Token, Assert.IsType<OperationCanceledException>(error).CancellationToken);
            else
                Assert.Equal("push rejected", Assert.IsType<IOException>(error).Message);
            await new GitRemoteCommandService((_, _, _) =>
            {
                File.AppendAllText(config, Added);
                return Task.CompletedTask;
            }).AddAsync(Resolve, "mirror", "target.git", null, default);
            Assert.Equal(Original + Added, File.ReadAllText(config));
        }
        else
        {
            Assert.Equal(Original + Added + otherWrite, File.ReadAllText(config));
            Assert.Contains("push rejected", error.Message);
            Assert.Contains("partly changed", error.Message);
            if (outcome == "cleanup fails") Assert.Contains("locked config", error.Message);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FailedUpdateReportsOnlyCompletedStepsAndPreservesCancellation(bool cancel)
    {
        using var root = TemporaryDirectory.Create("lovelygit-remote-partial-");
        var git = Directory.CreateDirectory(Path.Combine(root.Path, ".git")).FullName;
        var config = Path.Combine(git, "config");
        File.WriteAllText(config, Original + Added);
        using var source = new CancellationTokenSource();
        var calls = new List<string>();
        var service = new GitRemoteCommandService((_, args, token) =>
        {
            calls.Add(string.Join(" ", args));
            if (calls.Count == 1)
            {
                File.WriteAllText(config, Original + Added.Replace("target.git", "changed.git"));
                if (cancel) source.Cancel();
                return Task.CompletedTask;
            }
            throw new IOException("failed to set push URL");
        });

        var error = await Record.ExceptionAsync(() => service.UpdateAsync(
            token => ValueTask.FromResult(new GitRepositoryPaths(git, git, root.Path)),
            "mirror", "mirror", "changed.git", "push.git", source.Token));
        Assert.NotNull(error);
        Assert.Contains("partly changed", error.Message);
        Assert.Contains("mirror", error.Message);
        Assert.Equal(Original + Added.Replace("target.git", "changed.git"), File.ReadAllText(config));
        Assert.Equal(cancel ? 1 : 2, calls.Count);
        if (cancel)
            Assert.Equal(source.Token, Assert.IsType<OperationCanceledException>(error).CancellationToken);
        else
            Assert.Contains("failed to set push URL", error.Message);
    }
}
