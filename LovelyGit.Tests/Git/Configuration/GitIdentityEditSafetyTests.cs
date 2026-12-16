using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.Configuration;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

namespace LovelyGit.Tests.Git.Configuration;

public sealed class GitIdentityEditSafetyTests
{
    private const string Old = "[user]\nname = Pat\nemail = old@example.test\n";
    private const string New = "[user]\nname = Sam\nemail = new@example.test\n";

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(false, true)]
    public async Task AFailedOrCancelledSecondEditPublishesNeitherField(bool clear, bool cancel)
    {
        using var repo = TestIdentityRepository.Create();
        var config = Path.Combine(repo.GitDirectory, "config");
        File.WriteAllText(config, Old);
        using var cancellation = new CancellationTokenSource();
        var steps = new List<string>();
        var retry = false;
        Task Edit(GitRepositoryPaths paths, string file, string key, string? value, CancellationToken token)
        {
            Assert.NotEqual(config, file);
            Assert.Equal(Old, File.ReadAllText(config));
            steps.Add(key);
            if (key == "user.name")
            {
                File.WriteAllText(file, clear ? "[user]\nemail = old@example.test\n" :
                    Old.Replace("Pat", "Sam", StringComparison.Ordinal));
            }
            else if (!retry)
            {
                if (cancel) cancellation.Cancel();
                token.ThrowIfCancellationRequested();
                throw new IOException("email edit failed");
            }
            else File.WriteAllText(file, clear ? "" : New);
            return Task.CompletedTask;
        }

        var service = Create(repo, Edit);
        Task<GitCommitIdentity> Run(CancellationToken token) => clear
            ? service.ClearAsync(TestCheckout.At(repo.Path), token)
            : service.SaveAsync(TestCheckout.At(repo.Path), "Sam", "new@example.test", token);
        if (cancel) await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Run(cancellation.Token));
        else Assert.Equal("email edit failed", (await Assert.ThrowsAsync<IOException>(() => Run(default))).Message);
        Assert.Equal(["user.name", "user.email"], steps);
        Assert.Equal(Old, File.ReadAllText(config));
        AssertClean(repo);
        retry = true;
        var updated = await Run(default);
        Assert.Equal(clear ? null : "Sam", updated.Name);
        Assert.Equal(clear ? null : "new@example.test", updated.Email);
        Assert.Equal(clear ? "" : New, File.ReadAllText(config));
        AssertClean(repo);
    }

    [Theory]
    [InlineData("config")]
    [InlineData("foreign lock")]
    [InlineData("candidate")]
    [InlineData("cancel")]
    public async Task ALastMomentChangeCannotOverwriteConcurrentEdits(string scenario)
    {
        using var repo = TestIdentityRepository.Create();
        var paths = await TestCheckout.At(repo.Path)(default);
        var config = Path.Combine(repo.GitDirectory, "config");
        File.WriteAllText(config, Old);
        var stamp = File.GetLastWriteTimeUtc(config);
        var locked = config + ".lock";
        string? candidate = null;
        using var cancellation = new CancellationTokenSource();
        var edited = false;
        var service = Create(repo, (_, file, key, _, _) =>
        {
            if (key == "user.email")
            {
                File.WriteAllText(file, New);
                candidate = file;
            }
            return Task.CompletedTask;
        });
        ValueTask<GitRepositoryPaths> Resolve(CancellationToken token)
        {
            if (!edited && candidate != null && File.Exists(candidate))
            {
                edited = true;
                if (scenario == "config")
                {
                    File.WriteAllText(config, Old.Replace("Pat", "Lee", StringComparison.Ordinal));
                    File.SetLastWriteTimeUtc(config, stamp);
                }
                if (scenario == "foreign lock") File.WriteAllText(locked, "other process");
                if (scenario == "candidate") File.AppendAllText(candidate, "[core]\ncommentChar = #\n");
                if (scenario == "cancel") cancellation.Cancel();
            }
            token.ThrowIfCancellationRequested();
            return ValueTask.FromResult(paths);
        }
        Task Save() => service.SaveAsync(Resolve, "Sam", "new@example.test", cancellation.Token);
        if (scenario == "cancel") await Assert.ThrowsAnyAsync<OperationCanceledException>(Save);
        else
        {
            var error = await Assert.ThrowsAnyAsync<IOException>(Save);
            Assert.Contains(scenario == "foreign lock" ? "config.lock" : "changed", error.Message);
        }
        Assert.Equal(scenario == "config" ? Old.Replace("Pat", "Lee", StringComparison.Ordinal) : Old,
            File.ReadAllText(config));
        if (scenario == "foreign lock") Assert.Equal("other process", File.ReadAllText(locked));
        else Assert.False(File.Exists(locked));
        Assert.Empty(Directory.EnumerateFiles(repo.GitDirectory, ".lovelygit-identity-*"));
    }

    [Fact]
    public async Task FailureAfterPublicationExplainsThatBothFieldsMayHaveChanged()
    {
        using var repo = TestIdentityRepository.Create();
        var paths = await TestCheckout.At(repo.Path)(default);
        var config = Path.Combine(repo.GitDirectory, "config");
        File.WriteAllText(config, Old);
        var service = Create(repo, (_, file, _, _, _) =>
        {
            File.WriteAllText(file, New);
            return Task.CompletedTask;
        });
        ValueTask<GitRepositoryPaths> Resolve(CancellationToken token)
        {
            if (File.ReadAllText(config) == New) throw new InvalidOperationException("drive offline");
            return ValueTask.FromResult(paths);
        }
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.SaveAsync(Resolve, "Sam", "new@example.test", default));
        Assert.Contains("may have changed", error.Message);
        Assert.Contains("drive offline", error.Message);
        Assert.Equal(New, File.ReadAllText(config));
        AssertClean(repo);
    }

    [Fact]
    public async Task ExistingLockAndPreCancellationNeverStartEditing()
    {
        using var repo = TestIdentityRepository.Create();
        var config = Path.Combine(repo.GitDirectory, "config");
        File.WriteAllText(config, Old);
        File.WriteAllText(config + ".lock", "other");
        var service = Create(repo, (_, _, _, _, _) => throw new InvalidOperationException("unexpected Git command"));
        var busy = await Assert.ThrowsAsync<IOException>(() => service.ClearAsync(TestCheckout.At(repo.Path), default));
        Assert.Contains("config.lock", busy.Message);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.ClearAsync(
            _ => throw new InvalidOperationException("unexpected discovery"), new CancellationToken(true)));
        Assert.Equal("other", File.ReadAllText(config + ".lock"));
        Assert.Equal(Old, File.ReadAllText(config));
    }

    [Fact]
    public async Task WorktreeOverrideStaysIntactAndTheRepositoryDoesNotReceiveAnIneffectiveChange()
    {
        using var repo = TestIdentityRepository.Create();
        var config = Path.Combine(repo.GitDirectory, "config");
        const string extensions = "[extensions]\nworktreeConfig = true\n";
        File.WriteAllText(config, Old + extensions);
        var overlay = Path.Combine(repo.GitDirectory, "config.worktree");
        File.WriteAllText(overlay, Old);
        var service = Create(repo, (_, file, _, value, _) =>
        {
            File.WriteAllText(file, value == null ? extensions : New + extensions);
            return Task.CompletedTask;
        });
        var resolve = TestCheckout.At(repo.Path);
        var save = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.SaveAsync(resolve, "Sam", "new@example.test", default));
        Assert.Contains("overrides", save.Message);
        var clear = await Assert.ThrowsAsync<InvalidOperationException>(() => service.ClearAsync(resolve, default));
        Assert.Contains("worktree", clear.Message);
        Assert.Equal(Old + extensions, File.ReadAllText(config));
        Assert.Equal(Old, File.ReadAllText(overlay));
        AssertClean(repo);
    }

    private static GitCommitIdentityCommandService Create(TestIdentityRepository repo, EditIdentityField edit) =>
        new(edit, new NativeGitCommitIdentityReader(repo.CreateOptions()));

    private static void AssertClean(TestIdentityRepository repo)
    {
        Assert.False(File.Exists(Path.Combine(repo.GitDirectory, "config.lock")));
        Assert.Empty(Directory.EnumerateFiles(repo.GitDirectory, ".lovelygit-identity-*"));
    }
}
