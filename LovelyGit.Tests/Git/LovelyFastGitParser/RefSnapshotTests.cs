using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Refs;
using LovelyGit.Tests.Git.WorkingTree;

namespace LovelyGit.Tests.Git.LovelyFastGitParser;

public sealed class RefSnapshotTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void VanishedLooseRefIsAbsentWhenItsParentOrFileDisappears(bool missingParent)
    {
        using var root = TemporaryDirectory.Create("lovelygit-removed-ref-");
        var path = Path.Combine(root.Path, "refs", "heads", "topic");
        if (!missingParent) Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        Assert.False(GitLooseRefReader.TryReadObjectId(path, GitObjectFormat.Sha1, out _));
        Assert.False(File.Exists(path));
    }

    [Fact]
    public async Task LockFilesCannotAppearAsRefsOrDisplaceARealTagAtTheLimit()
    {
        using var root = TemporaryDirectory.Create("lovelygit-ref-locks-");
        var heads = Directory.CreateDirectory(Path.Combine(root.Path, "refs", "heads"));
        var tags = Directory.CreateDirectory(Path.Combine(root.Path, "refs", "tags"));
        var id = new string('d', 40);
        File.WriteAllText(Path.Combine(heads.FullName, "main"), id);
        File.WriteAllText(Path.Combine(tags.FullName, "v1"), id);
        var first = await GitRefReader.LoadRefsAsync(root.Path, GitObjectFormat.Sha1, 1, default);
        File.WriteAllText(Path.Combine(heads.FullName, "main.lock"), id);
        File.WriteAllText(Path.Combine(tags.FullName, "pending.lock"), id);
        var current = await GitRefReader.LoadRefsAsync(root.Path, GitObjectFormat.Sha1, 1, default);

        Assert.Equal(["refs/heads/main", "refs/tags/v1"], current.Keys.Order(StringComparer.Ordinal));
        Assert.Same(first, current);
        var summary = await GitRefSummaryReader.ReadAsync(root.Path, GitObjectFormat.Sha1, 1, default);
        Assert.Equal(["main", "v1"], summary.Refs.Select(item => item.Name));
    }

    [Theory]
    [InlineData("refs/heads/main", "refs/heads/main")]
    [InlineData("refs/tags/test", "refs/tags/test")]
    [InlineData("refs/remotes/origin/main", "refs/remotes/origin/main")]
    [InlineData("refs/stash", "refs/stash")]
    [InlineData("packed-refs", "refs/heads/main")]
    [InlineData("logs/refs/stash", "refs/stash")]
    public async Task SameSizeAndTimestampDoNotConcealANewTip(string file, string key)
    {
        using var root = TemporaryDirectory.Create("lovelygit-stale-tip-");
        var git = Directory.CreateDirectory(Path.Combine(root.Path, ".git")).FullName;
        var path = Path.Combine(git, file);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var original = new string('a', 40);
        var changed = new string('b', 40);
        string Record(string id) => file switch
        {
            "packed-refs" => $"{id} {key}\n",
            "logs/refs/stash" => $"{original} {id} User <a@b> 120 +0000\twork\n",
            _ => id + "\n",
        };
        File.WriteAllText(path, Record(original));
        var timestamp = File.GetLastWriteTimeUtc(path);
        var first = await LoadAsync(git);
        Assert.Equal(original, first[key].Target.Value);
        Assert.Same(first, await LoadAsync(git));

        File.WriteAllText(path, Record(changed));
        File.SetLastWriteTimeUtc(path, timestamp);
        Assert.Equal(timestamp, File.GetLastWriteTimeUtc(path));
        var current = await LoadAsync(git);

        Assert.Equal(changed, current[key].Target.Value);
        Assert.Equal(original, first[key].Target.Value);
        Assert.Same(current, await LoadAsync(git));
        Assert.Equal(Record(changed), File.ReadAllText(path));
    }

    [Fact]
    public async Task AtomicReplacementInTheMiddleOfAPackedFileRefreshesTheGraph()
    {
        using var root = TemporaryDirectory.Create("lovelygit-packed-swap-");
        var git = Directory.CreateDirectory(Path.Combine(root.Path, ".git")).FullName;
        var path = Path.Combine(git, "packed-refs");
        var old = new string('a', 40);
        var updated = new string('b', 40);
        PackedRefFixture.AddBranches(root.Path, old, 5000);
        const string branch = "perf/branch-2500";
        File.WriteAllText(Path.Combine(git, "HEAD"), $"ref: refs/heads/{branch}\n");
        using var first = await LovelyGitRepository.OpenAsync(root.Path, default);
        Assert.Equal(old, first.HeadTarget?.Value);

        var contents = File.ReadAllText(path);
        var stamp = File.GetLastWriteTimeUtc(path);
        var replacement = contents.Replace($"{old} refs/heads/{branch}", $"{updated} refs/heads/{branch}");
        Assert.NotEqual(contents, replacement);
        File.WriteAllText(path + ".lock", replacement);
        File.SetLastWriteTimeUtc(path + ".lock", stamp);
        File.Move(path + ".lock", path, overwrite: true);
        using var current = await LovelyGitRepository.OpenAsync(root.Path, default);

        Assert.Equal(updated, current.HeadTarget?.Value);
        Assert.True(current.TryGetBranch(branch, out var tip));
        Assert.Equal(updated, tip?.Target.Value);
        Assert.Equal(old, first.HeadTarget?.Value);
    }

    [Theory]
    [InlineData("packed-refs")]
    [InlineData("logs/refs/stash")]
    [InlineData("refs/heads/main")]
    public async Task UnreadableInputCannotReturnCachedRefsAndCanBeRetried(string file)
    {
        using var root = TemporaryDirectory.Create("lovelygit-ref-lock-");
        var path = Path.Combine(root.Path, file);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var id = new string('c', 40);
        var contents = file switch
        {
            "packed-refs" => $"{id} refs/heads/main\n",
            "logs/refs/stash" => $"{id} {id} User <a@b> 120 +0000\twork\n",
            _ => id + "\n",
        };
        File.WriteAllText(path, contents);
        Assert.Equal(id, Assert.Single(await LoadAsync(root.Path)).Value.Target.Value);
        using (File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            await Assert.ThrowsAnyAsync<IOException>(() => LoadAsync(root.Path));
        }
        Assert.Equal(id, Assert.Single(await LoadAsync(root.Path)).Value.Target.Value);
        Assert.Equal(contents, File.ReadAllText(path));
    }

    private static Task<IReadOnlyDictionary<string, GitRawRef>> LoadAsync(string git) =>
        GitRefReader.LoadRefsAsync(git, GitObjectFormat.Sha1, 500, default);
}
