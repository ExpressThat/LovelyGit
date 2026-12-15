using System.Diagnostics;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Refs;
using LovelyGit.Tests.Git.WorkingTree;
using Xunit.Abstractions;

namespace LovelyGit.Tests.Git.LovelyFastGitParser;

[Collection(PerformanceTestCollection.Name)]
public sealed class GraphStashPerformanceTests(ITestOutputHelper output)
{
    [Fact]
    public async Task GraphStartupKeepsEveryLabelWithoutLoadingTheStashMessages()
    {
        using var root = TemporaryDirectory.Create("lovelygit-shared-tip-");
        var head = InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(root.Path));
        const int branches = 2400;
        const int stashes = 2600;
        PackedRefFixture.AddBranches(root.Path, head, branches);
        var logs = Directory.CreateDirectory(Path.Combine(root.Path, ".git", "logs", "refs"));
        var entry = $"{head} {head} User <dev@example.invalid> 1700000000 +0000\t{new string('x', 1152)}";
        using (var writer = new StreamWriter(Path.Combine(logs.FullName, "stash")))
        {
            for (var index = 0; index < stashes; index++) writer.WriteLine(entry);
        }

        var before = GC.GetTotalAllocatedBytes(true);
        var started = Stopwatch.GetTimestamp();
        using var repository = await LovelyGitRepository.OpenAsync(root.Path, default);
        var starting = await repository.GetStartingCommitsAsync(default);
        var elapsed = Stopwatch.GetElapsedTime(started);
        var allocated = GC.GetTotalAllocatedBytes(true) - before;
        output.WriteLine($"GraphStashMs={elapsed.TotalMilliseconds:F2}, AllocatedBytes={allocated:N0}");

        var labels = Assert.Single(starting).Refs;
        Assert.Equal(branches + 1, labels.Count(item => item.Kind == GitRefKind.Head));
        Assert.Equal(stashes, labels.Count(item => item.Kind == GitRefKind.Stash));
        Assert.Equal(branches + stashes + 1, labels.Distinct().Count());
        Assert.Contains(labels, item => item.Name == "stash");
        Assert.Contains(labels, item => item.Name == "stash@{2599}");
        Assert.True(allocated < 5_500_000, $"Graph opening allocated {allocated:N0} bytes.");
    }

    [Fact]
    public async Task VeryLongMessageUsesBoundedScratchSpace()
    {
        using var root = TemporaryDirectory.Create("lovelygit-graph-log-size-");
        var logs = Directory.CreateDirectory(Path.Combine(root.Path, "logs", "refs"));
        var id = new string('a', 40);
        File.WriteAllText(Path.Combine(logs.FullName, "stash"),
            $"{id} {id} User <a@b> 123 +0100\t{new string('x', 2 * 1024 * 1024)}\n");
        var before = GC.GetTotalAllocatedBytes(true);
        var refs = await GitRefReader.LoadRefsAsync(root.Path, GitObjectFormat.Sha1, 0, default);
        var allocated = GC.GetTotalAllocatedBytes(true) - before;
        output.WriteLine($"StashMessageBytes={allocated:N0}");
        Assert.Equal(id, Assert.Single(refs).Value.Target.Value);
        Assert.True(allocated < 450_000, $"Long message allocated {allocated:N0} bytes.");
    }
}
