using ExpressThat.LovelyGit.Services.Git.WorkingTree;

namespace LovelyGit.Tests.Git.WorkingTree;

public sealed class GitIgnoreServiceTests
{
    [Fact]
    public async Task AddExactPathAsync_AddsEscapedSharedRuleThatGitHonors()
    {
        using var repository = CreateRepository();
        var relativePath = "build/[draft] file.txt";
        Directory.CreateDirectory(Path.Combine(repository.Path, "build"));
        await File.WriteAllTextAsync(Path.Combine(repository.Path, relativePath), "draft");
        var nativeChanges = new WorkingTreeChangeService();
        Assert.Contains(
            (await nativeChanges.GetChangesAsync(repository.Path, CancellationToken.None)).Untracked,
            file => file.Path == relativePath);

        var (result, _) = await new GitIgnoreService().AddExactPathAsync(
            TestCheckout.At(repository.Path),
            relativePath,
            GitIgnoreTarget.Shared,
            CancellationToken.None);

        Assert.True(result.Added);
        Assert.Equal(@"/build/\[draft\]\ file.txt", result.Pattern);
        Assert.Contains(result.Pattern, await File.ReadAllLinesAsync(
            Path.Combine(repository.Path, ".gitignore")));
        var ignored = await GitTestProcess.RunAsync(
            repository.Path,
            "check-ignore",
            "--",
            relativePath);
        Assert.Equal(relativePath, ignored.Trim());
        Assert.DoesNotContain(
            (await nativeChanges.GetChangesAsync(repository.Path, CancellationToken.None)).Untracked,
            file => file.Path == relativePath);
    }

    [Fact]
    public async Task AddExactPathAsync_AddsLocalRuleOnce()
    {
        using var repository = CreateRepository();
        var service = new GitIgnoreService();

        var (added, _) = await service.AddExactPathAsync(
            TestCheckout.At(repository.Path),
            "notes.local",
            GitIgnoreTarget.Local,
            CancellationToken.None);
        var (duplicate, _) = await service.AddExactPathAsync(
            TestCheckout.At(repository.Path),
            "notes.local",
            GitIgnoreTarget.Local,
            CancellationToken.None);

        Assert.True(added.Added);
        Assert.False(duplicate.Added);
        var lines = await File.ReadAllLinesAsync(
            Path.Combine(repository.Path, ".git", "info", "exclude"));
        Assert.Equal(1, lines.Count(line => line == "/notes.local"));
    }

    [Theory]
    [InlineData("../outside.txt")]
    [InlineData("docs/../build")]
    [InlineData("directory//name")]
    [InlineData("a/.git/index")]
    [InlineData("./file")]
    [InlineData("unsafe\0rule.txt")]
    [InlineData(".git/config")]
    [InlineData("unsafe\nrule.txt")]
    public async Task AddExactPathAsync_RejectsUnsafePaths(string path)
    {
        using var directory = TemporaryDirectory.Create("lovelygit-invalid-ignore-");
        var sentinel = Path.Combine(directory.Path, "sentinel.txt");
        await File.WriteAllTextAsync(sentinel, "unchanged");

        await Assert.ThrowsAsync<ArgumentException>(() => new GitIgnoreService().AddExactPathAsync(
            TestCheckout.At(directory.Path),
            path,
            GitIgnoreTarget.Shared,
            CancellationToken.None));
        Assert.Equal("unchanged", await File.ReadAllTextAsync(sentinel));
        Assert.False(File.Exists(Path.Combine(directory.Path, ".gitignore")));
    }

    [Fact]
    public async Task DirectoryComponentsFollowTheHostPathRules()
    {
        foreach (var path in new[] { "safe/D:/file", "safe/.. /file", ".git./config" })
        {
            Task Edit() => new GitIgnoreService().AddExactPathAsync(
                _ => throw new InvalidOperationException("discovery"), path, GitIgnoreTarget.Shared, default);
            if (OperatingSystem.IsWindows()) await Assert.ThrowsAsync<ArgumentException>(Edit);
            else Assert.Equal("discovery", (await Assert.ThrowsAsync<InvalidOperationException>(Edit)).Message);
        }
    }

    [Fact]
    public void BuildExactPattern_EscapesLiteralBackslashes()
    {
        Assert.Equal(@"/folder\\name.txt", GitIgnoreService.BuildExactPattern(@"folder\name.txt"));
    }

    private static TemporaryDirectory CreateRepository()
    {
        var repository = TemporaryDirectory.Create("lovelygit-ignore-command-");
        InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(repository.Path));
        return repository;
    }
}
