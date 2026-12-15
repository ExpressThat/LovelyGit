using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.CommitGraph;
using LovelyGit.Tests.Git.WorkingTree;

namespace LovelyGit.Tests.Git.CommitGraph;

public sealed class CommitGraphAvailabilityTests
{
    private static readonly RepositoryTemplate<string> History = new(
        "lovelygit-graph-availability-template-",
        directory =>
        {
            var initial = InitializedRepositoryTemplate.CopyInto(directory);
            new GitCliService().ExecuteBufferedAsync(
                ["commit", "--allow-empty", "-m", "Second"], directory.FullName).GetAwaiter().GetResult();
            return initial;
        });

    [Fact]
    public async Task UnbornBranchIsAnEmptyHistory()
    {
        using var folder = TemporaryDirectory.Create("lovelygit-graph-unborn-");
        InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(folder.Path));
        File.Delete(Branch(folder.Path));
        using var graph = await OpenAsync(folder.Path);

        var page = await graph.GetCommitGraphPageAsync(new(null, 0), 128);

        Assert.Empty(page.Response.Rows);
        Assert.Null(page.Response.UnavailableCommitHash);
        Assert.False(page.Response.HasMore);
        Assert.Equal("main", page.Response.CurrentBranchName);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UnreadableTipIsDistinguishableFromAnEmptyHistoryAndCanRecover(bool corrupt)
    {
        using var folder = TemporaryDirectory.Create("lovelygit-graph-unreadable-tip-");
        var hash = InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(folder.Path));
        var path = LooseObject(folder.Path, hash);
        var content = File.ReadAllBytes(path);
        if (corrupt) File.WriteAllBytes(path, [1, 2, 3]);
        else File.Delete(path);

        using var graph = await OpenAsync(folder.Path);
        var page = await graph.GetCommitGraphPageAsync(new(null, 0), 128);

        Assert.Empty(page.Response.Rows);
        Assert.Equal(hash, page.Response.UnavailableCommitHash);
        Assert.False(page.Response.HasMore);
        Assert.Equal(hash, File.ReadAllText(Branch(folder.Path)).Trim());

        File.WriteAllBytes(path, content);
        var recovered = await graph.GetCommitGraphPageAsync(new(null, 0), 128);
        Assert.Null(recovered.Response.UnavailableCommitHash);
        Assert.Equal(hash, Assert.Single(recovered.Response.Rows).Commit.Hash);
    }

    [Fact]
    public async Task UnreadableSiblingKeepsHealthyRowsAndWarningAcrossPagesAndReplay()
    {
        using var folder = TemporaryDirectory.Create("lovelygit-graph-sibling-");
        var initial = History.CopyInto(new DirectoryInfo(folder.Path));
        var unreadable = new string('d', 40);
        File.WriteAllText(Branch(folder.Path,"other"), unreadable + "\n");
        var id = Guid.NewGuid();
        using var graph = await OpenAsync(folder.Path, id);

        var first = await graph.GetCommitGraphPageAsync(new(null, 0), 1);
        Assert.Equal("Second", Assert.Single(first.Response.Rows).Commit.Message);
        Assert.True(first.Response.HasMore);
        Assert.Equal(unreadable, first.Response.UnavailableCommitHash);
        var second = await graph.GetCommitGraphPageAsync(first.NextCursor, 1);
        Assert.Equal(initial, Assert.Single(second.Response.Rows).Commit.Hash);
        Assert.Equal(unreadable, second.Response.UnavailableCommitHash);
        Assert.False(second.Response.HasMore);

        using var reopened = await OpenAsync(folder.Path, id);
        var replay = await reopened.GetCommitGraphPageAsync(first.NextCursor, 1);
        Assert.Equal(initial, Assert.Single(replay.Response.Rows).Commit.Hash);
        Assert.Equal(unreadable, replay.Response.UnavailableCommitHash);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task MissingParentIsReportedUnlessGitMarksTheChildAsShallow(bool shallow, bool retainParent)
    {
        using var folder = TemporaryDirectory.Create("lovelygit-graph-boundary-");
        var initial = History.CopyInto(new DirectoryInfo(folder.Path));
        var head = File.ReadAllText(Branch(folder.Path)).Trim();
        if (!retainParent) File.Delete(LooseObject(folder.Path, initial));
        if (shallow)
        {
            File.WriteAllText(Path.Combine(folder.Path, ".git", "shallow"), head + "\n");
            Assert.Equal(head, (await GitTestProcess.RunAsync(folder.Path, "rev-list", "HEAD")).Trim());
        }

        using var graph = await OpenAsync(folder.Path);
        var page = await graph.GetCommitGraphPageAsync(new(null, 0), 128);

        var row = Assert.Single(page.Response.Rows);
        Assert.Equal(head, row.Commit.Hash);
        Assert.Equal(shallow ? null : initial, page.Response.UnavailableCommitHash);
        Assert.Empty(row.EdgesBelow);
        Assert.Empty(row.ActiveLanesBelow);
        Assert.False(page.Response.HasMore);
        Assert.Equal(1, page.Response.TotalRows);
    }

    [Fact]
    public async Task InvalidShallowBoundaryFailsExplicitlyAndCanBeCorrected()
    {
        using var folder = TemporaryDirectory.Create("lovelygit-graph-corrupt-shallow-");
        History.CopyInto(new DirectoryInfo(folder.Path));
        var shallow = Path.Combine(folder.Path, ".git", "shallow");
        File.WriteAllText(shallow, "invalid\n");
        using var graph = await OpenAsync(folder.Path);
        var failure = await Assert.ThrowsAsync<InvalidDataException>(
            () => graph.GetCommitGraphPageAsync(new(null, 0), 128));
        Assert.Contains("shallow", failure.Message);
        File.Delete(shallow);
        var recovered = await graph.GetCommitGraphPageAsync(new(null, 0), 128);
        Assert.Equal(2, recovered.Response.Rows.Count);
        Assert.Null(recovered.Response.UnavailableCommitHash);
    }

    private static string Branch(string path, string name = "main") =>
        Path.Combine(path, ".git", "refs", "heads", name);

    private static string LooseObject(string path, string hash) =>
        Path.Combine(path, ".git", "objects", hash[..2], hash[2..]);

    private static async Task<CommitGraphManager> OpenAsync(string path, Guid? id = null)
    {
        var opened = await CommitGraphManager.TryOpenAsync(path, id ?? Guid.NewGuid(), null!);
        Assert.True(opened.Success, opened.Error);
        return Assert.IsType<CommitGraphManager>(opened.Graph);
    }
}
