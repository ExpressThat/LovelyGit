using System.Diagnostics;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Refs;
using LovelyGit.Tests.Git.WorkingTree;
using Xunit.Abstractions;

namespace LovelyGit.Tests.Git.LovelyFastGitParser;

[Collection(PerformanceTestCollection.Name)]
public sealed class RefSnapshotPerformanceTests(ITestOutputHelper output)
{
    [Fact]
    public void PaddedLooseTargetDoesNotAllocateTheEntireFile()
    {
        using var root = TemporaryDirectory.Create("lovelygit-padded-ref-");
        var path = Path.Combine(root.Path, "main");
        var id = new string('a', 40);
        File.WriteAllText(path, new string(' ', 2 * 1024 * 1024 - 15) + id + "\r\n");
        var before = GC.GetTotalAllocatedBytes(true);
        var parsed = GitLooseRefReader.TryReadObjectId(path, GitObjectFormat.Sha1, out var target);
        var allocated = GC.GetTotalAllocatedBytes(true) - before;
        output.WriteLine($"LooseRefBytes={allocated:N0}");
        Assert.True(parsed);
        Assert.Equal(id, target.Value);
        Assert.True(allocated < 120_000, $"Padded ref allocated {allocated:N0} bytes.");
        File.AppendAllText(path, "extra");
        Assert.False(GitLooseRefReader.TryReadObjectId(path, GitObjectFormat.Sha1, out _));
    }

    [Fact]
    public async Task WarmRefChecksKeepTheRawDictionaryAndLimitTemporaryObjects()
    {
        using var root = TemporaryDirectory.Create("lovelygit-warm-refs-");
        var git = Directory.CreateDirectory(Path.Combine(root.Path, ".git")).FullName;
        var target = new string('a', 40);
        PackedRefFixture.AddBranches(root.Path, target, 4000);
        // Exercise the tag limit and the cost of checking loose metadata.
        var tags = Directory.CreateDirectory(Path.Combine(git, "refs", "tags"));
        for (var i = 0; i < 500; i++)
            File.WriteAllText(Path.Combine(tags.FullName, $"v{i}"), target + "\n");

        var first = await LoadAsync();
        Assert.Equal(4500, first.Count);
        var before = GC.GetTotalAllocatedBytes(true);
        var started = Stopwatch.GetTimestamp();
        for (var i = 0; i < 5; i++) Assert.Same(first, await LoadAsync());
        var elapsed = Stopwatch.GetElapsedTime(started);
        var allocated = GC.GetTotalAllocatedBytes(true) - before;
        output.WriteLine($"WarmRefsMs={elapsed.TotalMilliseconds:F2}, AllocatedBytes={allocated:N0}");
        Assert.True(allocated < 2_500_000, $"Five warm checks allocated {allocated:N0} bytes.");

        Task<IReadOnlyDictionary<string, GitRawRef>> LoadAsync() =>
            GitRefReader.LoadRefsAsync(git, GitObjectFormat.Sha1, 500, default);
    }
}
