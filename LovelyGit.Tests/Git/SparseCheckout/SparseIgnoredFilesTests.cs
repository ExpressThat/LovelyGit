using System.Text;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.SparseCheckout;

namespace LovelyGit.Tests.Git.SparseCheckout;

public sealed class SparseIgnoredFilesTests
{
    [Theory]
    [InlineData("root.local", "docs/file.txt", false)]
    [InlineData("src/config.local", "src/file.txt", false)]
    [InlineData("src/keep/deep/cache/", "src/keep/file.txt", false)]
    [InlineData("src/keep-old/cache/", "src/keep-old/file.txt", true)]
    [InlineData("src/temp/cache/", "src/temp-other/file.txt", false)]
    [InlineData("src/temp/ignored", "src/temp/other/file.txt", true)]
    [InlineData("src/Private/ignored", "src/private/file.txt", true)]
    [InlineData("別/秘密.local", "別/ファイル", true)]
    [InlineData("cache/ignored", "cache/", true)]
    [InlineData("cache/ignored", "cache", false)]
    public void OnlyExcludedTrackedDirectoriesAreAtRisk(string ignored, string tracked, bool conflict)
    {
        var check = new SparseIgnoredFiles();
        check.AddIgnored(ignored);
        check.ApplySelection("docs\nsrc/keep\n", default);
        if (conflict)
        {
            var error = Assert.Throws<InvalidOperationException>(() => check.CheckTracked(tracked));
            Assert.Contains(ignored, error.Message);
        }
        else
        {
            check.CheckTracked(tracked);
        }
    }

    [Fact]
    public void SelectingACaseVariantDoesNotAuthorizeRemovalOfAnIgnoredPath()
    {
        var check = new SparseIgnoredFiles();
        check.AddIgnored("Src/keep/important.local");
        check.ApplySelection("src/keep\n", default);
        Assert.Throws<InvalidOperationException>(() => check.CheckTracked("Src/keep/file.txt"));
    }

    [Fact]
    public async Task StreamPreservesWhitespaceMultibyteAndEmbeddedLineBreaks()
    {
        string[] paths = ["a/\nname", "src/é\t/", "  lead /name ", "文/件", "trailing/"];
        using var stream = new Fragments(Encoding.UTF8.GetBytes(string.Join('\0', paths) + "\0"));
        var read = new List<string>();
        await SparseIgnoredFiles.ReadPathsAsync(stream, path => read.Add(path.ToString()), default);
        Assert.Equal(paths, read);
    }

    [Theory]
    [InlineData("partial")]
    [InlineData("oversized")]
    [InlineData("encoding")]
    public async Task IncompleteListsCannotAuthorizeChanges(string problem)
    {
        byte[] bytes = problem switch
        {
            "partial" => "missing terminator"u8.ToArray(),
            "encoding" => [0xff, 0],
            _ => Encoding.UTF8.GetBytes(new string('x', 100_000) + "\0"),
        };
        using var stream = new MemoryStream(bytes);
        var count = 0;
        var error = await Record.ExceptionAsync(() =>
            SparseIgnoredFiles.ReadPathsAsync(stream, _ => count++, default));
        if (problem == "encoding") Assert.IsType<DecoderFallbackException>(error);
        else Assert.IsType<InvalidDataException>(error);
        Assert.Equal(0, count);
    }

    [Fact]
    public async Task ACancelledScanDoesNotVisitTheNextPath()
    {
        using var source = new CancellationTokenSource();
        using var stream = new MemoryStream("first\0second\0"u8.ToArray());
        var seen = new List<string>();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            SparseIgnoredFiles.ReadPathsAsync(stream, path =>
            {
                seen.Add(path.ToString());
                source.Cancel();
            }, source.Token));
        Assert.Equal(["first"], seen);
    }

    [Fact]
    public async Task AlreadySparseIndexProtectsLocalWorkWhenSwitchingCones()
    {
        using var repo = SparseRepository.Create();
        var git = new GitCliService();
        await git.ExecuteBufferedAsync(["sparse-checkout", "set", "--cone", "--sparse-index", "src/feature"], repo.Path);
        var info = Path.Combine(repo.Path, ".git", "info");
        var spec = Path.Combine(info, "sparse-checkout");
        var original = File.ReadAllBytes(spec);
        File.AppendAllText(Path.Combine(info, "exclude"), "\n*.local\nbuild/\n");
        var local = Path.Combine(repo.Path, "src", "feature", "settings.local");
        File.WriteAllText(local, "local work");
        var cache = Directory.CreateDirectory(Path.Combine(repo.Path, "build"));
        File.WriteAllText(Path.Combine(cache.FullName, "keep.bin"), "build");
        var service = new GitSparseCheckoutCommandService(git, new NativeSparseCheckoutReader());
        var resolve = TestCheckout.At(repo.Path);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ExecuteAsync(resolve, SparseCheckoutAction.Set, true, "docs", default));
        Assert.Contains("settings.local", error.Message);
        Assert.Equal(original, File.ReadAllBytes(spec));
        Assert.Equal("local work", File.ReadAllText(local));
        Assert.False(File.Exists(Path.Combine(repo.Path, "docs", "readme.md")));

        var expanded = await service.ExecuteAsync(resolve, SparseCheckoutAction.Set, true, "src/feature\ndocs", default);
        Assert.True(expanded.ConeMode);
        Assert.True(File.Exists(Path.Combine(repo.Path, "docs", "readme.md")));
        Assert.Equal("build", File.ReadAllText(Path.Combine(cache.FullName, "keep.bin")));
        Assert.Equal("local work", File.ReadAllText(local));
    }

    private sealed class Fragments(byte[] bytes) : MemoryStream(bytes)
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken token = default) =>
            base.ReadAsync(buffer[..Math.Min(buffer.Length, 2)], token);
    }
}
