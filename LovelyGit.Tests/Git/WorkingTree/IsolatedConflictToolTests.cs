using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using LovelyGit.Tests.Git.RepositoryOperations;

namespace LovelyGit.Tests.Git.WorkingTree;

public sealed class IsolatedConflictToolTests(ConflictRepositoryFixture fixture)
    : IClassFixture<ConflictRepositoryFixture>
{
    private const string Shared = "shared.txt";

    [Theory]
    [InlineData("\n<<<<<<< ours", true)]
    [InlineData("\n>>>>>>> theirs", true)]
    [InlineData("\n<<<<<<>", false)]
    [InlineData(" >>>>>>>", false)]
    public async Task MarkerChecksMatchTheBuiltInEditorAcrossBufferBoundaries(string suffix, bool expected)
    {
        using var repo = fixture.CreateCopy();
        var target = Path.Combine(repo.Path, Shared);
        var text = new string('x', 8188) + suffix;
        File.WriteAllText(target, text);
        Assert.Equal(expected, ConflictResolutionService.ContainsConflictMarkers(text));
        Assert.Equal(expected, await ConflictExternalMergeToolService.ContainsMarkersAsync(target, default));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PublishesJustTheSelectedPathAndPreservesIndependentStaging(bool delete)
    {
        using var repo = fixture.CreateCopy();
        const string other = "other.txt";
        var target = Path.Combine(repo.Path, Shared);
        var original = File.ReadAllText(target);
        string? directory = null;
        GitIndexEntry? staged = null;
        var runner = new Runner(async (snapshot, git, path, token) =>
        {
            directory = snapshot.IndexDirectory;
            Assert.Equal([Shared], Directory.GetFiles(snapshot.WorkTreeDirectory).Select(Path.GetFileName));
            await ResolveCopyAsync(repo, snapshot, git, path, delete, token);
            Assert.Equal(original, File.ReadAllText(target));
            Assert.Equal(3, (await EntriesAsync(repo, path)).Count);
            File.WriteAllText(Path.Combine(repo.Path, other), "independent");
            await repo.RunGitAsync("add", "--", other);
            staged = Assert.Single(await EntriesAsync(repo, other));
        });

        await new ConflictExternalMergeToolService(runner, repo.Git)
            .OpenAsync(TestCheckout.At(repo.Path), Shared, default);

        Assert.NotNull(directory);
        Assert.False(Directory.Exists(directory));
        Assert.Equal(staged, Assert.Single(await EntriesAsync(repo, other)));
        var entries = await EntriesAsync(repo, Shared);
        if (delete)
        {
            Assert.False(File.Exists(target));
            Assert.Empty(entries);
        }
        else
        {
            Assert.Equal("resolved", File.ReadAllText(target));
            Assert.Equal(0, Assert.Single(entries).Stage);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task StaleSuccessKeepsTheToolOutputSeparate(bool changeOperation)
    {
        using var repo = fixture.CreateCopy();
        var target = Path.Combine(repo.Path, Shared);
        var index = Path.Combine(repo.Path, ".git", "index");
        var before = File.ReadAllBytes(index);
        var original = File.ReadAllText(target);
        string? directory = null;
        var runner = new Runner(async (snapshot, git, path, token) =>
        {
            directory = snapshot.IndexDirectory;
            await ResolveCopyAsync(repo, snapshot, git, path, false, token);
            if (changeOperation) File.Delete(Path.Combine(repo.Path, ".git", "MERGE_HEAD"));
            else File.WriteAllText(target, "new draft");
        });
        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new ConflictExternalMergeToolService(runner, repo.Git)
                .OpenAsync(TestCheckout.At(repo.Path), Shared, default));

        const string marker = "Merge result saved separately at ";
        Assert.Contains(marker, failure.Message);
        var result = failure.Message[(failure.Message.IndexOf(marker, StringComparison.Ordinal) + marker.Length)..];
        Assert.Equal(Path.TrimEndingDirectorySeparator(Path.GetTempPath()), Path.GetDirectoryName(result));
        Assert.StartsWith("lovelygit-merge-result-", Path.GetFileName(result));
        try
        {
            Assert.Contains(changeOperation ? "operation changed" : "result changed", failure.Message);
            Assert.Equal("resolved", File.ReadAllText(result));
            Assert.Equal(changeOperation ? original : "new draft", File.ReadAllText(target));
            Assert.Equal(before, File.ReadAllBytes(index));
            Assert.NotNull(directory);
            Assert.False(Directory.Exists(directory));
        }
        finally
        {
            File.Delete(result);
        }
    }

    [Theory]
    [InlineData("cancel", "")]
    [InlineData("index", "did not return a Git index")]
    [InlineData("unmerged", "unmerged")]
    [InlineData("deleted", "do not match")]
    public async Task IncompleteToolResultNeverReachesTheLiveCheckout(string scenario, string message)
    {
        using var repo = fixture.CreateCopy();
        using var cancellation = new CancellationTokenSource();
        var target = Path.Combine(repo.Path, Shared);
        var index = Path.Combine(repo.Path, ".git", "index");
        var before = File.ReadAllBytes(index);
        var original = File.ReadAllText(target);
        string? directory = null;
        var runner = new Runner(async (snapshot, git, path, token) =>
        {
            directory = snapshot.IndexDirectory;
            var copy = Path.Combine(snapshot.WorkTreeDirectory, path);
            File.WriteAllText(copy, "draft");
            switch (scenario)
            {
                case "index":
                    File.Delete(snapshot.IndexPath);
                    break;
                case "cancel":
                    cancellation.Cancel();
                    token.ThrowIfCancellationRequested();
                    break;
                case "deleted":
                    await ResolveCopyAsync(repo, snapshot, git, path, false, token);
                    File.Delete(copy);
                    break;
            }
        });
        Task Open() => new ConflictExternalMergeToolService(runner, repo.Git)
            .OpenAsync(TestCheckout.At(repo.Path), Shared, cancellation.Token);
        if (scenario == "cancel")
            await Assert.ThrowsAnyAsync<OperationCanceledException>(Open);
        else
            Assert.Contains(message, (await Assert.ThrowsAsync<InvalidOperationException>(Open)).Message);
        Assert.NotNull(directory);
        Assert.False(Directory.Exists(directory));
        Assert.Equal(original, File.ReadAllText(target));
        Assert.Equal(before, File.ReadAllBytes(index));
    }

    private static async Task ResolveCopyAsync(TestRepository repo, ConflictToolSnapshot snapshot,
        string git, string path, bool delete, CancellationToken token)
    {
        var copy = Path.Combine(snapshot.WorkTreeDirectory, path);
        if (delete) File.Delete(copy);
        else File.WriteAllText(copy, "resolved");
        await repo.Git.CreateCommand(["add", "-A", "--", path], snapshot.WorkTreeDirectory,
            environmentVariables: snapshot.EnvironmentForGit(git)).ExecuteAsync(token);
    }

    private static Task<IReadOnlyList<GitIndexEntry>> EntriesAsync(TestRepository repo, string path) =>
        new GitIndexReader().ReadEntriesForPathAsync(Path.Combine(repo.Path, ".git"), GitObjectFormat.Sha1,
            path, default);

    private sealed class Runner(Func<ConflictToolSnapshot, string, string, CancellationToken, Task> run)
        : IConflictMergeToolRunner
    {
        public async Task<ConflictMergeToolResult> RunAsync(
            ConflictToolSnapshot snapshot, string git, string path, CancellationToken token)
        {
            await run(snapshot, git, path, token);
            return new ConflictMergeToolResult(0, "", "");
        }
    }
}
