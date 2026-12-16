using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.Lfs;
using LovelyGit.Tests.Git.WorkingTree;

namespace LovelyGit.Tests.Git.Lfs;

public sealed class LfsCommandTests
{
    private readonly NativeGitLfsStateReader _reader = new(new GitCliService());

    [Theory]
    [InlineData(GitLfsAction.Track)]
    [InlineData(GitLfsAction.Untrack)]
    public void RejectsEmbeddedControlsAndOversizedPatternsBeforeGit(GitLfsAction action)
    {
        var limit = new string('a', 4096);
        Assert.Equal(limit, GitLfsCommandService.BuildArguments(action, limit)[^1]);
        foreach (var value in new[] { limit + "b", "a\rb", "a\0b" })
        {
            var error = Assert.Throws<ArgumentException>(() => GitLfsCommandService.BuildArguments(action, value));
            Assert.Equal("pattern", error.ParamName);
        }
    }

    [Fact]
    public async Task ReadsSplitTokensAndKeepsAHashInsideALongPattern()
    {
        using var root = TemporaryDirectory.Create("lovelygit-lfs-blocks-");
        var path = Path.Combine(root.Path, ".gitattributes");
        var split = new string('x', 16_384 - 4);
        var longer = new string('a', 16_384) + "#" + new string('b', 17_000);
        File.WriteAllText(path, $"{split} filter=lfs\r\n{longer} filter=lfs\n  # ignored filter=lfs");
        var patterns = await NativeGitLfsStateReader.ReadPatternsAsync(root.Path, default);
        Assert.Equal([split, longer], patterns);
    }

    [Fact]
    public async Task MissingFileDoesNotSwallowCancellation()
    {
        using var root = TemporaryDirectory.Create("lovelygit-lfs-absent-");
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            NativeGitLfsStateReader.ReadPatternsAsync(root.Path, new CancellationToken(true)));
        Assert.Empty(Directory.EnumerateFileSystemEntries(root.Path));
    }

    [Theory]
    [InlineData(GitLfsAction.Track, true)]
    [InlineData(GitLfsAction.Track, false)]
    [InlineData(GitLfsAction.Untrack, true)]
    [InlineData(GitLfsAction.Untrack, false)]
    public async Task VerifiesTheExactPatternPastTheDisplayLimit(GitLfsAction action, bool applied)
    {
        using var root = TemporaryDirectory.Create("lovelygit-lfs-overflow-");
        var path = Path.Combine(root.Path, ".gitattributes");
        const string pattern = "extra files/**";
        var tracking = action == GitLfsAction.Track;
        using (var writer = File.CreateText(path))
        {
            for (var i = 0; i < 10_000; i++) writer.WriteLine($"asset-{i} filter=lfs");
            writer.WriteLine("extra[[:space:]]files/** filter=lfs-old");
            writer.WriteLine("extra[[:space:]]files/**.bin filter=lfs");
            if (tracking == applied) writer.Write("extra[[:space:]]files/** filter=lfs");
        }
        var before = File.ReadAllBytes(path);
        var service = new GitLfsCommandService((_, _, _) => Task.FromResult((0, "", "")), _reader);
        var run = service.ExecuteAsync(Checkout(root.Path), action, pattern, default);
        if (applied)
        {
            var state = await run;
            Assert.Equal(10_000, state.TrackedPatterns.Count);
            Assert.Equal("asset-0", state.TrackedPatterns[0]);
            Assert.Equal("asset-9999", state.TrackedPatterns[^1]);
        }
        else
        {
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() => run);
            Assert.Contains(tracking ? "did not add" : "did not remove", error.Message);
        }
        Assert.Equal(before, File.ReadAllBytes(path));
    }

    [Theory]
    [InlineData("remote rejected", "other", "remote rejected")]
    [InlineData("", "error on stdout", "error on stdout")]
    [InlineData(" ", "", "Git LFS could not complete the operation.")]
    public async Task FailedGitReportsTheReasonAndLeavesLocalFilesAlone(string stderr, string stdout, string expected)
    {
        using var root = TemporaryDirectory.Create("lovelygit-lfs-failure-");
        var path = Path.Combine(root.Path, ".gitattributes");
        File.WriteAllText(path, "keep");
        var service = new GitLfsCommandService((_, _, _) => Task.FromResult((1, stdout, stderr)), _reader);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ExecuteAsync(Checkout(root.Path), GitLfsAction.Fetch, null, default));
        Assert.Equal(expected, error.Message);
        Assert.Equal("keep", File.ReadAllText(path));
    }

    [Fact]
    public async Task AnAttributesDirectoryIsNotAnEmptyPatternList()
    {
        using var root = TemporaryDirectory.Create("lovelygit-lfs-invalid-");
        var path = Directory.CreateDirectory(Path.Combine(root.Path, ".gitattributes"));
        var writes = 0;
        var service = new GitLfsCommandService((_, _, _) =>
        {
            writes++;
            return Task.FromResult((0, "", ""));
        }, _reader);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ExecuteAsync(Checkout(root.Path), GitLfsAction.Untrack, "*.asset", default));
        Assert.Contains(".gitattributes", error.Message);
        Assert.Equal(0, writes);
        Assert.Empty(path.EnumerateFileSystemInfos());
    }

    [Fact]
    public async Task AReadFailureAfterGitExplainsWhatCompletedAndDoesNotRepeatTheCommand()
    {
        using var root = TemporaryDirectory.Create("lovelygit-lfs-refresh-");
        var writes = 0;
        var path = Path.Combine(root.Path, ".gitattributes");
        var service = new GitLfsCommandService((_, _, _) =>
        {
            writes++;
            Directory.CreateDirectory(path);
            return Task.FromResult((0, "", ""));
        }, _reader);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ExecuteAsync(Checkout(root.Path), GitLfsAction.Pull, null, default));
        Assert.Contains("finished", error.Message);
        Assert.Contains("Refresh", error.Message);
        Assert.Equal(1, writes);
        Assert.True(Directory.Exists(path));
    }

    [Fact]
    public async Task ChangedCheckoutDuringRefreshCannotReturnEarlierPatterns()
    {
        using var root = TemporaryDirectory.Create("lovelygit-lfs-late-");
        var original = Checkout(root.Path);
        using var other = TemporaryDirectory.Create("lovelygit-lfs-next-");
        var replacement = Checkout(other.Path);
        var checks = 0;
        var writes = 0;
        var service = new GitLfsCommandService((path, _, _) =>
        {
            writes++;
            File.WriteAllText(Path.Combine(path, ".gitattributes"), "*.bin filter=lfs");
            return Task.FromResult((0, "", ""));
        }, _reader);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ExecuteAsync(token => ++checks == 3 ? replacement(token) : original(token),
                GitLfsAction.Track, "*.bin", default));
        Assert.Contains("may have changed", error.Message);
        Assert.Equal(1, writes);
        Assert.Equal("*.bin filter=lfs", File.ReadAllText(Path.Combine(root.Path, ".gitattributes")));
        Assert.False(File.Exists(Path.Combine(other.Path, ".gitattributes")));
    }

    [Fact]
    public async Task CancellationBeforeGitStopsTheEditAndLateCancellationStillVerifiesIt()
    {
        using var root = TemporaryDirectory.Create("lovelygit-lfs-cancel-");
        var resolve = Checkout(root.Path);
        using var early = new CancellationTokenSource();
        using var late = new CancellationTokenSource();
        var attributes = Path.Combine(root.Path, ".gitattributes");
        var writes = 0;
        var service = new GitLfsCommandService((_, _, _) =>
        {
            writes++;
            File.WriteAllText(attributes, "*.zip filter=lfs");
            late.Cancel();
            return Task.FromResult((0, "", ""));
        }, _reader);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            service.ExecuteAsync(async token =>
            {
                var paths = await resolve(token);
                early.Cancel();
                return paths;
            }, GitLfsAction.Track, "*.zip", early.Token));
        Assert.Equal(0, writes);
        Assert.False(File.Exists(attributes));
        var state = await service.ExecuteAsync(resolve, GitLfsAction.Track, "*.zip", late.Token);
        Assert.Equal(["*.zip"], state.TrackedPatterns);
        Assert.Equal(1, writes);
    }

    private static ResolveSavedCheckout Checkout(string path)
    {
        Directory.CreateDirectory(Path.Combine(path, ".git"));
        return TestCheckout.At(path);
    }
}
