using System.Diagnostics;
using ExpressThat.LovelyGit.Services.Git.Bisect;
using ExpressThat.LovelyGit.Services.Git.Cli;
using Xunit.Abstractions;

namespace LovelyGit.Tests.Git.Bisect;

[Collection(PerformanceTestCollection.Name)]
public sealed class NativeGitBisectStateReaderPerformanceTests(ITestOutputHelper output)
{
    private static readonly RepositoryTemplate<string> ReadTemplate = new(
        "lovelygit-bisect-read-template-",
        InitializeReadTemplate,
        prewarmCopies: 1);
    private static readonly RepositoryTemplate<StartState> StartTemplate = new(
        "lovelygit-bisect-start-template-",
        InitializeStartTemplate,
        prewarmCopies: 1);

    [Fact]
    public async Task ReadAsync_RefreshesLargeRefRepositoryWithinSessionBudget()
    {
        var (directory, commit) = ReadTemplate.CreateCopy("lovelygit-bisect-performance-");
        try
        {
            var reader = new NativeGitBisectStateReader();
            var allocatedBefore = GC.GetTotalAllocatedBytes(precise: true);
            var startedAt = Stopwatch.GetTimestamp();

            GitBisectState? state = null;
            for (var iteration = 0; iteration < 5; iteration++)
            {
                state = await reader.ReadAsync(directory.FullName, CancellationToken.None);
            }

            var elapsed = Stopwatch.GetElapsedTime(startedAt);
            var allocated = GC.GetTotalAllocatedBytes(true) - allocatedBefore;
            output.WriteLine($"ElapsedMs={elapsed.TotalMilliseconds:F2}; AllocatedBytes={allocated:N0}");
            Assert.True(state!.IsActive);
            Assert.Equal(commit, state.BadCommit);
            Assert.Equal(commit, state.FirstBadCommit);
            Assert.Single(state.GoodCommits);
            Assert.True(elapsed < TimeSpan.FromMilliseconds(100), $"Refreshes took {elapsed}.");
            Assert.True(allocated < 1_000_000, $"Refreshes allocated {allocated:N0} bytes.");
        }
        finally
        {
            RepositoryTemplateLifetime.DeleteDirectory(directory);
        }
    }

    [Fact]
    public async Task StartAsync_DoesNotScaleWithUnrelatedRefs()
    {
        var (directory, fixture) = StartTemplate.CreateCopy("lovelygit-bisect-start-performance-");
        try
        {
            var git = new GitCliService();
            var reader = new NativeGitBisectStateReader();
            var service = new GitBisectCommandService(new GitOperationService(git), reader);
            var allocatedBefore = GC.GetTotalAllocatedBytes(precise: true);
            var startedAt = Stopwatch.GetTimestamp();

            var state = await service.ExecuteAsync(
                TestCheckout.At(directory.FullName), GitBisectAction.Start, fixture.Good, CancellationToken.None);

            var elapsed = Stopwatch.GetElapsedTime(startedAt);
            var allocated = GC.GetTotalAllocatedBytes(true) - allocatedBefore;
            output.WriteLine($"StartElapsedMs={elapsed.TotalMilliseconds:F2}; AllocatedBytes={allocated:N0}");
            Assert.True(state.IsActive);
            Assert.Equal(fixture.Bad, state.BadCommit);
            Assert.Equal([fixture.Good], state.GoodCommits);
            Assert.True(elapsed < TimeSpan.FromMilliseconds(200), $"Start took {elapsed}.");
            Assert.True(allocated < 1_200_000, $"Start allocated {allocated:N0} bytes.");
        }
        finally
        {
            RepositoryTemplateLifetime.DeleteDirectory(directory);
        }
    }

    [Fact]
    public async Task ReadAsync_ScansLongLogWithoutAllocatingPerLine()
    {
        var (directory, commit) = ReadTemplate.CreateCopy("lovelygit-bisect-log-");
        try
        {
            var log = Path.Combine(directory.FullName, ".git", "BISECT_LOG");
            var skipped = $"# possible first bad commit: [{new string('d', 40)}] skipped";
            File.WriteAllLines(log, Enumerable.Repeat(skipped, 10_000));
            File.AppendAllText(log, $"# first 'bad' commit: [{commit}] subject\r\n{skipped}");
            var reader = new NativeGitBisectStateReader();
            var before = GC.GetTotalAllocatedBytes(true);
            var started = Stopwatch.GetTimestamp();
            var result = await reader.ReadAsync(directory.FullName, CancellationToken.None);
            var elapsed = Stopwatch.GetElapsedTime(started);
            var bytes = GC.GetTotalAllocatedBytes(true) - before;

            output.WriteLine($"LongLogMs={elapsed.TotalMilliseconds:F2}; AllocatedBytes={bytes:N0}");
            Assert.Equal(commit, result.FirstBadCommit);
            Assert.True(bytes < 700_000, $"Long log allocated {bytes:N0} bytes.");
        }
        finally
        {
            RepositoryTemplateLifetime.DeleteDirectory(directory);
        }
    }

    [Fact]
    public async Task MultiMegabyteLineDoesNotRequireALineSizedBuffer()
    {
        var (directory, commit) = ReadTemplate.CreateCopy("lovelygit-bisect-stream-");
        try
        {
            var log = Path.Combine(directory.FullName, ".git", "BISECT_LOG");
            var chunk = new string('x', 4096);
            using (var writer = File.CreateText(log))
            {
                for (var index = 0; index < 1024; index++) writer.Write(chunk);
                writer.Write($"\n# first bad commit: [{commit}] result");
            }
            var reader = new NativeGitBisectStateReader();
            var before = GC.GetTotalAllocatedBytes(true);
            var result = await reader.ReadAsync(directory.FullName, default);
            var bytes = GC.GetTotalAllocatedBytes(true) - before;

            Assert.Equal(commit, result.FirstBadCommit);
            output.WriteLine($"FourMiBLineBytes={bytes:N0}");
            Assert.True(bytes < 700_000, $"A single long line allocated {bytes:N0} bytes.");
            using (var stream = File.OpenWrite(log))
            {
                stream.Position = 2 * 1024 * 1024;
                stream.WriteByte((byte)'y');
            }
            var changed = await reader.ReadAsync(directory.FullName, default);
            Assert.NotEqual(result.StateId, changed.StateId);
            Assert.Equal(commit, changed.FirstBadCommit);
        }
        finally
        {
            RepositoryTemplateLifetime.DeleteDirectory(directory);
        }
    }

    private static void SeedSession(string repositoryPath, string commit, int extraRefCount)
    {
        var gitDirectory = Path.Combine(repositoryPath, ".git");
        PackedRefFixture.AddBranches(repositoryPath, commit, extraRefCount);
        var bisect = Directory.CreateDirectory(Path.Combine(gitDirectory, "refs", "bisect"));
        File.WriteAllText(Path.Combine(bisect.FullName, "bad"), commit + "\n");
        File.WriteAllText(Path.Combine(bisect.FullName, $"good-{commit}"), commit + "\n");
        File.WriteAllText(Path.Combine(gitDirectory, "BISECT_START"), "master\n");
        File.WriteAllText(
            Path.Combine(gitDirectory, "BISECT_LOG"),
            $"# first bad commit: [{commit}] subject\n");
    }

    private static string InitializeReadTemplate(DirectoryInfo directory)
    {
        var commit = InitializedRepositoryTemplate.CopyInto(directory, "master");
        SeedSession(directory.FullName, commit, 1_500);
        return commit;
    }

    private static StartState InitializeStartTemplate(DirectoryInfo directory)
    {
        var good = InitializedRepositoryTemplate.CopyInto(directory, "master");
        var git = new GitCliService();
        git.ExecuteBufferedAsync(["commit", "--allow-empty", "-m", "Known bad"], directory.FullName)
            .GetAwaiter().GetResult();
        var bad = File.ReadAllText(Path.Combine(
            directory.FullName, ".git", "refs", "heads", "master")).Trim();
        PackedRefFixture.AddBranches(directory.FullName, bad, 1_500);
        return new StartState(good, bad);
    }

    private sealed record StartState(string Good, string Bad);
}
