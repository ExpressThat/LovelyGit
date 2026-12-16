using System.Text;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;

namespace LovelyGit.Tests.Git.WorkingTree;

public sealed class GitIgnoreEditRuleTests
{
    [Fact]
    public async Task AnUnreadableRuleSourceCannotBeTreatedAsPermissionToWrite()
    {
        using var directory = TemporaryDirectory.Create("lovelygit-ignore-config-");
        InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(directory.Path));
        var root = directory.Path;
        var config = Path.Combine(root, ".git", "config");
        var original = await File.ReadAllTextAsync(config);
        var file = Path.Combine(root, ".gitignore");
        const string text = "/file\n!file\n";
        await File.WriteAllTextAsync(file, text);
        var service = new GitIgnoreService();
        var checkout = await TestCheckout.At(root)(default);
        await File.WriteAllTextAsync(config, "[broken\n");
        var failure = await Assert.ThrowsAsync<IOException>(() => service.AddExactPathAsync(
            _ => ValueTask.FromResult(checkout), "file", GitIgnoreTarget.Shared, default));
        Assert.Contains("verify ignore exceptions", failure.Message);
        Assert.Equal(text, await File.ReadAllTextAsync(file));
        Assert.False(File.Exists(file + ".lock"));
        await File.WriteAllTextAsync(config, original);
        var (retry, _) = await service.AddExactPathAsync(TestCheckout.At(root), "file", GitIgnoreTarget.Shared, default);
        Assert.True(retry.Added);
        Assert.Equal(text + "/file\n", await File.ReadAllTextAsync(file));
    }

    [Theory]
    [InlineData(GitIgnoreTarget.Local, "notes.tmp", ".gitignore")]
    [InlineData(GitIgnoreTarget.Shared, "docs/notes.tmp", "docs/.gitignore")]
    public async Task AStrongerExceptionExplainsWhyTheSelectedDestinationCannotIgnoreTheFile(
        GitIgnoreTarget target, string name, string overridePath)
    {
        using var directory = TemporaryDirectory.Create("lovelygit-ignore-precedence-");
        InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(directory.Path));
        var rule = Path.Combine(directory.Path, overridePath);
        Directory.CreateDirectory(Path.GetDirectoryName(rule)!);
        File.WriteAllText(rule, "!*.tmp\n");
        var destination = target == GitIgnoreTarget.Shared ? ".gitignore" : ".git/info/exclude";
        var service = new GitIgnoreService();
        var resolve = TestCheckout.At(directory.Path);
        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.AddExactPathAsync(resolve, name, target, default));
        Assert.Contains(overridePath, failure.Message);
        Assert.False(File.Exists(Path.Combine(directory.Path, destination)));
        Assert.Equal("!*.tmp\n", File.ReadAllText(rule));
        File.WriteAllText(rule, "!*.log\n");
        var (success, _) = await service.AddExactPathAsync(resolve, name, target, default);
        Assert.True(success.Added);
        Assert.Equal(name, (await GitTestProcess.RunAsync(directory.Path, "check-ignore", "--", name)).Trim());
    }

    [Fact]
    public async Task ADirectoryReportedByGitRetainsItsTrailingSlash()
    {
        using var directory = TemporaryDirectory.Create("lovelygit-ignore-directory-");
        InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(directory.Path));
        var (result, _) = await new GitIgnoreService().AddExactPathAsync(
            TestCheckout.At(directory.Path), "nested/", GitIgnoreTarget.Shared, default);
        Assert.Equal("/nested/", result.Pattern);
        Assert.Equal(result.Pattern, Assert.Single(File.ReadAllLines(Path.Combine(directory.Path, ".gitignore"))));
    }

    [Theory]
    [InlineData("\n", true)]
    [InlineData("\r\n", false)]
    public async Task ANewExactRuleCanOverrideALaterExceptionAndPreservesExistingBytes(string ending, bool final)
    {
        using var directory = TemporaryDirectory.Create("lovelygit-ignore-order-");
        InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(directory.Path));
        var target = Path.Combine(directory.Path, ".gitignore");
        var before = $"/build.tmp{ending}!*.tmp" + (final ? ending : "");
        await File.WriteAllTextAsync(target, before, Encoding.UTF8);
        var original = File.ReadAllBytes(target);
        var service = new GitIgnoreService();
        var resolve = TestCheckout.At(directory.Path);
        var (result, _) = await service.AddExactPathAsync(resolve, "build.tmp", GitIgnoreTarget.Shared, default);
        Assert.True(result.Added);
        var after = File.ReadAllBytes(target);
        Assert.Equal(original, after[..original.Length]);
        Assert.Equal((final ? "" : ending) + "/build.tmp" + ending, Encoding.UTF8.GetString(after[original.Length..]));
        var (repeat, _) = await service.AddExactPathAsync(resolve, "build.tmp", GitIgnoreTarget.Shared, default);
        Assert.False(repeat.Added);
        Assert.Equal(after, File.ReadAllBytes(target));
        Assert.Equal("build.tmp", (await GitTestProcess.RunAsync(
            directory.Path, "check-ignore", "--", "build.tmp")).Trim());
    }

    [Theory]
    [InlineData(65536, "/file", true)]
    [InlineData(65534, "/file", true)]
    [InlineData(65530, "/file\r\n", true)]
    [InlineData(65532, "/fi\rle", false)]
    [InlineData(65534, "/filename", false)]
    [InlineData(65536, "#/file", false)]
    public async Task MatchesOnlyExactRulesAcrossReadBoundaries(int offset, string line, bool expected)
    {
        var text = new string('a', offset - 1) + "\n" + line;
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(text));
        var scan = new GitIgnoreRuleScan("/file");
        await scan.ReadAsync(stream, default);
        Assert.Equal(expected, scan.Listed);
    }

    [Fact]
    public async Task NullBytesInExistingFileNeverProduceAMixedEncoding()
    {
        using var directory = TemporaryDirectory.Create("lovelygit-ignore-encoding-");
        InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(directory.Path));
        var target = Path.Combine(directory.Path, ".gitignore");
        await File.WriteAllTextAsync(target, "preserve", Encoding.Unicode);
        var before = File.ReadAllBytes(target);
        var error = await Assert.ThrowsAsync<InvalidDataException>(() => new GitIgnoreService()
            .AddExactPathAsync(TestCheckout.At(directory.Path), "cache", GitIgnoreTarget.Shared, default));
        Assert.Contains("UTF-8", error.Message);
        Assert.Equal(before, File.ReadAllBytes(target));
        Assert.False(File.Exists(target + ".lock"));
    }
}
