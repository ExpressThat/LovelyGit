using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.SparseCheckout;

namespace LovelyGit.Tests.Git.SparseCheckout;

public sealed class SparseSafetyTests
{
    [Fact]
    public async Task PatternModeKeepsTheFinalRuleWhenItReincludesADirectory()
    {
        using var repo = SparseRepository.Create();
        const string rules = "/src/other/\n!/src/other/\n/src/other/";
        var service = new GitSparseCheckoutCommandService(new GitCliService(), new NativeSparseCheckoutReader());
        var state = await service.ExecuteAsync(TestCheckout.At(repo.Path), SparseCheckoutAction.Set, false, rules, default);
        Assert.True(File.Exists(Path.Combine(repo.Path, "src", "other", "file.txt")));
        Assert.False(File.Exists(Path.Combine(repo.Path, "src", "feature", "file.txt")));
        Assert.Equal(rules, state.PatternText);
    }

    [Fact]
    public async Task NarrowingTheCheckoutRefusesToDeleteIgnoredFilesAndAllowsRetry()
    {
        using var repo = SparseRepository.Create();
        var ignored = Path.Combine(repo.Path, "src", "feature", "dev.local");
        var untracked = Path.Combine(repo.Path, "src", "other", "notes.txt");
        var edited = Path.Combine(repo.Path, "src", "other", "file.txt");
        Directory.CreateDirectory(Path.Combine(repo.Path, ".git", "info"));
        File.AppendAllText(Path.Combine(repo.Path, ".git", "info", "exclude"), "\n*.local\n");
        File.WriteAllText(ignored, "local settings");
        File.WriteAllText(untracked, "important notes");
        File.WriteAllText(edited, "uncommitted work");
        var service = new GitSparseCheckoutCommandService(new GitCliService(), new NativeSparseCheckoutReader());
        var index = Path.Combine(repo.Path, ".git", "index");
        var before = File.ReadAllBytes(index);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ExecuteAsync(TestCheckout.At(repo.Path), SparseCheckoutAction.Set, true, "docs", default));
        Assert.Contains("ignored", error.Message);
        Assert.Contains("src/feature/dev.local", error.Message);
        Assert.Equal("local settings", File.ReadAllText(ignored));
        Assert.Equal(before, File.ReadAllBytes(index));
        Assert.False(File.Exists(Path.Combine(repo.Path, ".git", "info", "sparse-checkout")));
        Assert.Equal("important notes", File.ReadAllText(untracked));
        Assert.Equal("uncommitted work", File.ReadAllText(edited));

        var state = await service.ExecuteAsync(TestCheckout.At(repo.Path), SparseCheckoutAction.Set, true,
            "docs\nsrc/feature", default);
        Assert.True(state.Enabled);
        Assert.Equal("local settings", File.ReadAllText(ignored));
        Assert.Equal("important notes", File.ReadAllText(untracked));
        Assert.Equal("uncommitted work", File.ReadAllText(edited));
    }

    [Fact]
    public async Task RootAndUnrelatedBuildFoldersDoNotBlockConeMode()
    {
        using var repo = SparseRepository.Create();
        var info = Directory.CreateDirectory(Path.Combine(repo.Path, ".git", "info"));
        File.AppendAllText(Path.Combine(info.FullName, "exclude"), "\n*.local\nbuild/\n");
        string[] names = ["root.local", "src/dev.local", "build/cache.txt", "src/build/cache.txt"];
        foreach (var name in names)
        {
            var file = Path.Combine(repo.Path, name);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, "keep");
        }
        var service = new GitSparseCheckoutCommandService(new GitCliService(), new NativeSparseCheckoutReader());
        var state = await service.ExecuteAsync(TestCheckout.At(repo.Path), SparseCheckoutAction.Set, true, "src/feature", default);
        Assert.True(state.Enabled);
        Assert.False(File.Exists(Path.Combine(repo.Path, "src", "other", "file.txt")));
        foreach (var name in names) Assert.Equal("keep", File.ReadAllText(Path.Combine(repo.Path, name)));
    }

    [Fact]
    public async Task IgnoredSubfolderOfRemovedTrackedDirectoryIsProtected()
    {
        using var repo = SparseRepository.Create();
        var info = Directory.CreateDirectory(Path.Combine(repo.Path, ".git", "info"));
        File.AppendAllText(Path.Combine(info.FullName, "exclude"), "\ncache/\n");
        var cache = Directory.CreateDirectory(Path.Combine(repo.Path, "src", "other", "cache"));
        var local = Path.Combine(cache.FullName, "data.bin");
        File.WriteAllText(local, "keep");
        var service = new GitSparseCheckoutCommandService(new GitCliService(), new NativeSparseCheckoutReader());
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ExecuteAsync(TestCheckout.At(repo.Path), SparseCheckoutAction.Set, true, "src/feature", default));
        Assert.Contains("src/other/cache", error.Message);
        Assert.Equal("keep", File.ReadAllText(local));
        Assert.True(File.Exists(Path.Combine(repo.Path, "src", "other", "file.txt")));
    }

    [Fact]
    public async Task NonConeExclusionLeavesIgnoredFilesInPlace()
    {
        using var repo = SparseRepository.Create();
        var info = Directory.CreateDirectory(Path.Combine(repo.Path, ".git", "info"));
        File.AppendAllText(Path.Combine(info.FullName, "exclude"), "\n*.local\n");
        var local = Path.Combine(repo.Path, "src", "other", "settings.local");
        File.WriteAllText(local, "keep");
        var service = new GitSparseCheckoutCommandService(new GitCliService(), new NativeSparseCheckoutReader());
        var state = await service.ExecuteAsync(TestCheckout.At(repo.Path), SparseCheckoutAction.Set, false, "/docs/", default);
        Assert.False(state.ConeMode);
        Assert.Equal("keep", File.ReadAllText(local));
        Assert.False(File.Exists(Path.Combine(repo.Path, "src", "other", "file.txt")));
    }

    [Theory]
    [InlineData(@"\#literal")]
    [InlineData(@"\!literal")]
    [InlineData(@"/src/\*/")]
    [InlineData(@"/src/\?/")]
    public void PatternModePreservesEscapes(string pattern)
    {
        Assert.Equal(pattern + "\n", GitSparseCheckoutCommandService.NormalizePatternText(pattern, false));
    }
}
