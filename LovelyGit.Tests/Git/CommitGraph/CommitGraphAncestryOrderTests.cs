using ExpressThat.LovelyGit.Services.Git.CommitGraph;
using ExpressThat.LovelyGit.Services.Git.CommitGraph.Models;
using LovelyGit.Tests.Git.WorkingTree;

namespace LovelyGit.Tests.Git.CommitGraph;

public sealed class CommitGraphAncestryOrderTests
{
    private static readonly RepositoryTemplate<string> MergeHistory = new(
        "lovelygit-graph-order-template-",
        directory =>
        {
            var initial = InitializedRepositoryTemplate.CopyInto(directory, "master");
            GitFastImportFixtureSeeder.SeedOctopusAsync(directory.FullName, initial).GetAwaiter().GetResult();
            return initial;
        });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task MergePrecedesParentsAcrossClockSkewAndCursorReplay(bool keepBranchTips)
    {
        using var directory = TemporaryDirectory.Create("lovelygit-graph-order-");
        var initial = MergeHistory.CopyInto(new DirectoryInfo(directory.Path));
        // The imported tips have identical timestamps. The base has a newer clock.
        if (keepBranchTips)
        {
            File.WriteAllText(Path.Combine(directory.Path, ".git", "refs", "heads", "base"), initial + "\n");
        }
        else
        {
            // Keep only the merge so the reader discovers all competing parents while paging.
            await GitTestProcess.RunAsync(directory.Path, "branch", "-D", "one", "two", "three");
        }
        var repositoryId = Guid.NewGuid();
        using var graph = await OpenAsync(directory.Path, repositoryId);
        var page = await graph.GetCommitGraphPageAsync(new CommitGraphCursorState(null, 0), 1);
        var first = Assert.Single(page.Response.Rows);
        Assert.True(page.Response.HasMore);
        Assert.Equal("Octopus merge", first.Commit.Message);
        Assert.True(first.IsMergeCommit);
        var cursor = page.NextCursor;
        var rows = new List<CommitGraphRow> { first };
        while (page.Response.HasMore)
        {
            Assert.True(rows.Count < 5);
            page = await graph.GetCommitGraphPageAsync(page.NextCursor, 1);
            rows.Add(Assert.Single(page.Response.Rows));
        }

        Assert.Equal(Enumerable.Range(0, 5), rows.Select(row => row.RowIndex));
        Assert.Equal(5, rows.Select(row => row.Commit.Hash).Distinct().Count());
        Assert.Equal(initial, rows[^1].Commit.Hash);
        Assert.Equal(new[] { "one", "three", "two" },
            rows.Skip(1).Take(3).Select(row => row.Commit.Message).Order(StringComparer.Ordinal));

        using var reopened = await OpenAsync(directory.Path, repositoryId);
        var resumed = await reopened.GetCommitGraphPageAsync(cursor, 10);
        Assert.False(resumed.Response.HasMore);
        Assert.Equal(rows.Skip(1).Select(row => (row.Commit.Hash, row.RowIndex, row.Lane)),
            resumed.Response.Rows.Select(row => (row.Commit.Hash, row.RowIndex, row.Lane)));
    }

    [Fact]
    public async Task CancelledPageCanBeRetriedWithoutDroppingItsFirstCommit()
    {
        using var directory = TemporaryDirectory.Create("lovelygit-graph-retry-");
        var initial = MergeHistory.CopyInto(new DirectoryInfo(directory.Path));
        using var graph = await OpenAsync(directory.Path, Guid.NewGuid());
        var first = await graph.GetCommitGraphPageAsync(new CommitGraphCursorState(null, 0), 1);
        var cursor = first.NextCursor;
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => graph.GetCommitGraphPageAsync(cursor, 1, cancellation.Token));
        var retry = await graph.GetCommitGraphPageAsync(cursor, 10);

        Assert.Equal(4, retry.Response.Rows.Count);
        Assert.Equal(initial, retry.Response.Rows[^1].Commit.Hash);
        Assert.Equal(Enumerable.Range(1, 4), retry.Response.Rows.Select(row => row.RowIndex));
        Assert.False(retry.Response.HasMore);
    }

    private static async Task<CommitGraphManager> OpenAsync(string path, Guid repositoryId)
    {
        var opened = await CommitGraphManager.TryOpenAsync(path, repositoryId, null!);
        Assert.True(opened.Success, opened.Error);
        return Assert.IsType<CommitGraphManager>(opened.Graph);
    }
}
