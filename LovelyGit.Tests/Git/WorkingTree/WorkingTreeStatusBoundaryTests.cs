using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;

namespace LovelyGit.Tests.Git.WorkingTree;

public sealed class WorkingTreeStatusBoundaryTests
{
    [Fact]
    public async Task LastDirectoryOverflowDoesNotLoseUntrackedFilesOrPreloadAnOversizedList()
    {
        using var directory = TemporaryDirectory.Create("lovelygit-status-boundary-");
        InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(directory.Path), "main");
        File.WriteAllText(Path.Combine(directory.Path, "tracked.txt"), "base");
        await GitTestProcess.RunAsync(directory.Path, "add", "tracked.txt");
        await GitTestProcess.RunAsync(directory.Path, "commit", "-m", "seed");

        var changes = new WorkingTreeStatusListService(new GitCliService());
        var summary = new WorkingTreePreliminarySummaryService();
        const int limit = WorkingTreePagingPolicy.MaximumEagerChanges;
        var expected = new List<string>();
        for (var i = 0; i <= limit; i++)
        {
            var name = $"note-{i:D4}.txt";
            File.WriteAllText(Path.Combine(directory.Path, name), "note");
            expected.Add(name);
            if (expected.Count < limit) continue;

            var status = await changes.GetChangesAsync(directory.Path, CancellationToken.None);
            Assert.True(status.IsComplete);
            Assert.Equal(expected, status.Untracked.Select(file => file.Path));
            Assert.Equal(expected.Count, status.TotalCount);

            var preview = await summary.GetSummaryAsync(
                directory.Path,
                Path.Combine(directory.Path, ".git"),
                CancellationToken.None);
            Assert.Equal(expected.Count, preview.TotalCount);
            Assert.Equal(expected.Count == limit, preview.ShouldPreloadChanges);
        }
    }
}
