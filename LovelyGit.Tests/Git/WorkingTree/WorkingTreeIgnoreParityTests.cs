using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;

namespace LovelyGit.Tests.Git.WorkingTree;

public sealed class WorkingTreeIgnoreParityTests
{
    [Fact]
    public async Task NestedIgnoreRulesOverrideRootPatternsOnlyWithinTheirSubtree()
    {
        using var directory = CreateRepository();
        var root = directory.Path;
        Write(root, ".gitignore", "*.log\n*.tmp\n");
        Write(root, "src/.gitignore", "!keep.log\n/local.txt\ngenerated/\n*.map\n");
        Write(root, "src/sub/.gitignore", "!keep.tmp\n!keep.map\n");
        Write(root, "src/keep.log");
        Write(root, "src/sub/keep.log");
        Write(root, "src/sub/keep.tmp");
        Write(root, "src/sub/keep.map");
        Write(root, "src/sub/hide.map");
        Write(root, "src/sub/local.txt");
        Write(root, "src/local.txt");
        Write(root, "src/generated/hidden.txt");
        Write(root, "other/keep.log");
        Write(root, "other/show.map");
        Write(root, "other/generated/visible.txt");
        var service = new WorkingTreeStatusListService(new GitCliService());

        await AssertMatchesGitAsync(service, root);
        Write(root, "src/.gitignore", "!other.log\n");
        await AssertMatchesGitAsync(service, root);
    }

    [Fact]
    public async Task ParentNegationCanReopenADirectoryButCannotBypassAnExcludedAncestor()
    {
        using var directory = CreateRepository();
        var root = directory.Path;
        Write(root, ".gitignore", "cache/\n!cache/\ncache/*\n!cache/visible/\nblocked/\n!blocked/sub/file.txt\n");
        Write(root, "cache/hidden.txt");
        Write(root, "cache/visible/file.txt");
        Write(root, "blocked/sub/file.txt");
        await AssertMatchesGitAsync(new WorkingTreeStatusListService(new GitCliService()), root);
    }

    [Fact]
    public async Task NestedRepositoryIsOneEntryAndNeverExposesMetadata()
    {
        using var directory = CreateRepository();
        var child = Directory.CreateDirectory(Path.Combine(directory.Path, "other"));
        InitializedRepositoryTemplate.CopyInto(child);
        Write(child.FullName, "untracked.txt");
        await AssertMatchesGitAsync(new WorkingTreeStatusListService(new GitCliService()), directory.Path);
    }

    [Fact]
    public async Task DirectoryRuleDoesNotMatchARegularFileWithTheSameName()
    {
        using var directory = CreateRepository();
        Write(directory.Path, ".gitignore", "cache/\n");
        Write(directory.Path, "a/cache");
        Write(directory.Path, "b/cache/temp.dat");
        await AssertMatchesGitAsync(new WorkingTreeStatusListService(new GitCliService()), directory.Path);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RepositoryCasePolicyAppliesToLiteralSuffixAndGlobRules(bool ignoreCase)
    {
        using var directory = CreateRepository();
        var root = directory.Path;
        File.AppendAllText(Path.Combine(root, ".git", "config"), $"\n[core]\n\tignorecase = {ignoreCase}\n");
        Write(root, ".gitignore", "logs/\n*.cache\noutput-?.txt\n");
        Write(root, "LOGS/debug.txt");
        Write(root, "other/file.CACHE");
        Write(root, "OUTPUT-a.txt");
        Write(root, "other/show.txt");
        await AssertMatchesGitAsync(new WorkingTreeStatusListService(new GitCliService()), root);
    }

    [Fact]
    public async Task NestedRulesDoNotHideUpdatesToReincludedFilesFromTheWatcher()
    {
        using var directory = CreateRepository();
        var root = directory.Path;
        Write(root, ".gitignore", "*.tmp\n");
        Write(root, "app/.gitignore", "!included.tmp\nhidden.txt\n");
        var id = Guid.NewGuid();
        var messages = new WorkingTreeLocationTests.Changes();
        using var watcher = new WorkingTreeWatcherService(messages, null!);
        await watcher.SwitchActiveRepositoryAsync(id, root);
        Write(root, "signal.txt");
        await messages.ChangeAsync();
        Write(root, "app/hidden.txt");
        Write(root, "app/included.tmp");
        var notification = await messages.ChangeAsync();
        Assert.Equal(id, notification.RepositoryId);
        Assert.DoesNotContain(notification.ObservedChanges, change => change.Path == "app/hidden.txt");
        var result = await new WorkingTreeStatusListService(new GitCliService())
            .GetChangesAsync(root, CancellationToken.None);
        Assert.Contains(result.Untracked, file => file.Path == "app/included.tmp");
        Assert.DoesNotContain(result.Untracked, file => file.Path == "app/hidden.txt");
    }

    [Theory]
    [InlineData("temp[!0-9].txt")]
    [InlineData("temp[z-a].txt")]
    public async Task CharacterClassesMatchGitAndUnsupportedRangesDoNotBreakRefresh(string pattern)
    {
        using var directory = CreateRepository();
        var root = directory.Path;
        Write(root, "src/.gitignore", pattern + "\n");
        Write(root, "src/temp1.txt");
        Write(root, "src/tempa.txt");
        Write(root, "src/temp!.txt");
        var service = new WorkingTreeStatusListService(new GitCliService());
        await AssertMatchesGitAsync(service, root);
        Write(root, "src/.gitignore", "*.txt\n");
        await AssertMatchesGitAsync(service, root);
    }

    [Fact]
    public async Task FallbackFailsVisiblyAndRecoversWhenRepositoryConfigIsRepaired()
    {
        using var directory = CreateRepository();
        var root = directory.Path;
        var config = Path.Combine(root, ".git", "config");
        var saved = File.ReadAllText(config);
        Write(root, "src/.gitignore", "temp[z-a].txt\n");
        Write(root, "src/kept.txt", "sample");
        var service = new WorkingTreeStatusListService(new GitCliService());
        File.AppendAllText(config, "\n[broken section\n");

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.GetChangesAsync(root, CancellationToken.None));

        Assert.Contains("config", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("sample", File.ReadAllText(Path.Combine(root, "src", "kept.txt")));
        File.WriteAllText(config, saved);
        await AssertMatchesGitAsync(service, root);
    }

    private static async Task AssertMatchesGitAsync(WorkingTreeStatusListService service, string root)
    {
        var git = await GitTestProcess.RunAsync(
            root, "--no-optional-locks", "status", "--porcelain=v1", "--untracked-files=all", "-z");
        var paths = git.Split('\0', StringSplitOptions.RemoveEmptyEntries);
        Assert.NotEmpty(paths);
        Assert.All(paths, path => Assert.StartsWith("?? ", path));
        var expected = paths.Select(record => record[3..]).Order(StringComparer.Ordinal).ToArray();
        var result = await service.GetChangesAsync(root, CancellationToken.None);

        Assert.True(result.IsComplete);
        Assert.Equal(expected, result.Untracked.Select(file => file.Path));
        Assert.Equal(expected.Length, result.TotalCount);
    }

    private static TemporaryDirectory CreateRepository()
    {
        var directory = TemporaryDirectory.Create("lovelygit-ignore-parity-");
        InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(directory.Path));
        var git = Path.Combine(directory.Path, ".git");
        var excludes = Path.Combine(git, "empty").Replace('\\', '/');
        File.WriteAllText(excludes, "");
        File.AppendAllText(Path.Combine(git, "config"), $"\n[core]\n\texcludesfile = \"{excludes}\"\n");
        return directory;
    }

    private static void Write(string root, string relative, string text = "text")
    {
        var path = Path.Combine(root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }
}
