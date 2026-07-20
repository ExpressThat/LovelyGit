using System.Diagnostics;
using System.Text;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Refs;
using Xunit.Abstractions;

namespace LovelyGit.Tests.Git.LovelyFastGitParser;

[Collection(PerformanceTestCollection.Name)]
public sealed class PackedRefSummaryPerformanceTests(ITestOutputHelper output)
{
    private const string ObjectId = "0123456789012345678901234567890123456789";
    private const int PackedTagCount = 38_000;

    [Fact]
    public async Task ChromiumScalePackedRefsRemainBounded()
    {
        using var directory = new PackedRefDirectory();
        await GitRefSummaryReader.ReadAsync(
            directory.Path, GitObjectFormat.Sha1, 500, CancellationToken.None);
        GC.Collect();
        var allocatedBefore = GC.GetTotalAllocatedBytes(precise: true);
        var startedAt = Stopwatch.GetTimestamp();
        GitRefSummary? summary = null;
        for (var iteration = 0; iteration < 10; iteration++)
        {
            summary = await GitRefSummaryReader.ReadAsync(
                directory.Path, GitObjectFormat.Sha1, 500, CancellationToken.None);
        }

        var elapsed = Stopwatch.GetElapsedTime(startedAt);
        var allocated = GC.GetTotalAllocatedBytes(true) - allocatedBefore;
        output.WriteLine($"ElapsedMs={elapsed.TotalMilliseconds:F2}");
        output.WriteLine($"AllocatedBytes={allocated:N0}");
        Assert.Equal("main", summary!.CurrentBranchName);
        Assert.Equal(501, summary.Refs.Count);
        Assert.True(elapsed < TimeSpan.FromMilliseconds(400), $"Reads took {elapsed}.");
        Assert.True(allocated < 6_000_000, $"Reads allocated {allocated:N0} bytes.");
    }

    private sealed class PackedRefDirectory : IDisposable
    {
        private readonly DirectoryInfo _directory =
            Directory.CreateTempSubdirectory("lovelygit-packed-ref-performance-");

        public PackedRefDirectory()
        {
            Directory.CreateDirectory(System.IO.Path.Combine(_directory.FullName, "refs"));
            File.WriteAllText(
                System.IO.Path.Combine(_directory.FullName, "HEAD"),
                "ref: refs/heads/main\n");
            var contents = new StringBuilder(PackedTagCount * 64);
            contents.Append(ObjectId).Append(" refs/heads/main\n");
            for (var index = 0; index < PackedTagCount; index++)
            {
                contents.Append(ObjectId).Append(" refs/tags/tag-").Append(index).Append('\n');
            }
            File.WriteAllText(
                System.IO.Path.Combine(_directory.FullName, "packed-refs"),
                contents.ToString());
        }

        public string Path => _directory.FullName;

        public void Dispose() => RepositoryTemplateLifetime.DeleteDirectory(_directory);
    }
}
