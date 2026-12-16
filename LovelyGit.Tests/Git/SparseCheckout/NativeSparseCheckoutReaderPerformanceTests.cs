using System.Diagnostics;
using System.Text;
using System.Text.Json;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.SparseCheckout;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.SparseCheckout;
using Xunit.Abstractions;

namespace LovelyGit.Tests.Git.SparseCheckout;

[Collection(PerformanceTestCollection.Name)]
public sealed class NativeSparseCheckoutReaderPerformanceTests(ITestOutputHelper output)
{
    [Fact]
    public async Task MeasureIgnoredFileProtectionIncludingGit()
    {
        using var repo = SparseRepository.Create();
        var paths = await TestCheckout.At(repo.Path)(default);
        var git = new GitCliService();
        var root = Directory.CreateDirectory(Path.Combine(repo.Path, "build"));
        var cache = Path.Combine(root.FullName, "cache.bin");
        File.WriteAllText(cache, "keep");
        File.AppendAllText(Path.Combine(repo.Path, ".git", "info", "exclude"), "\nbuild/\n");
        var selection = string.Join('\n', Enumerable.Range(0, 100_000).Select(i => $"modules/module-{i}"));
        var index = Path.Combine(repo.Path, ".git", "index");
        var original = File.ReadAllBytes(index);
        var before = GC.GetTotalAllocatedBytes(precise: true);
        var start = Stopwatch.GetTimestamp();
        await SparseIgnoredFiles.CheckAsync(git, paths, selection, default);
        var elapsed = Stopwatch.GetElapsedTime(start);
        var bytes = GC.GetTotalAllocatedBytes(precise: true) - before;
        output.WriteLine($"IgnoredWithGitMs={elapsed.TotalMilliseconds:F2}; AllocatedBytes={bytes:N0}");
        Assert.Equal(original, File.ReadAllBytes(index));
        Assert.Equal("keep", File.ReadAllText(cache));
        Assert.False(File.Exists(Path.Combine(repo.Path, ".git", "info", "sparse-checkout")));
    }

    [Fact]
    public void CheckIgnoredDirectoriesDoesNotCopyEverySelectedPath()
    {
        var input = string.Join('\n', Enumerable.Range(0, 100_000).Select(i => $"modules/module-{i}"));
        Check("modules/module-99999\n");
        var before = GC.GetAllocatedBytesForCurrentThread();
        var start = Stopwatch.GetTimestamp();
        var candidates = Check(input);
        var elapsed = Stopwatch.GetElapsedTime(start);
        var bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        output.WriteLine($"IgnoredCheckMs={elapsed.TotalMilliseconds:F2}; AllocatedBytes={bytes:N0}");
        var error = Assert.Throws<InvalidOperationException>(() => candidates.CheckTracked("modules/private/doc.md"));
        Assert.Contains("local.ini", error.Message);
        Assert.True(bytes < 500_000, $"Checking ignored directories allocated {bytes:N0} bytes.");

        static SparseIgnoredFiles Check(string input)
        {
            var check = new SparseIgnoredFiles();
            check.AddIgnored("modules/module-99999/cache/");
            check.AddIgnored("modules/private/local.ini");
            check.ApplySelection(input, default);
            check.CheckTracked("modules/module-99999/file");
            return check;
        }
    }

    private static readonly RepositoryTemplate<bool> Template = new(
        "lovelygit-sparse-performance-template-",
        InitializeTemplate,
        prewarmCopies: 2);

    [Fact]
    public async Task ReadAsync_LoadsLargePatternListWithinManagerBudget()
    {
        var (directory, _) = Template.CreateCopy("lovelygit-sparse-performance-");
        try
        {
            // Check the actual copied input and report its first filesystem access separately.
            // The timed call still opens the file, reads every byte and normalizes every line.
            var file = Path.Combine(directory.FullName, ".git", "info", "sparse-checkout");
            var fixtureStart = Stopwatch.GetTimestamp();
            var source = await File.ReadAllTextAsync(file);
            var fixtureRead = Stopwatch.GetElapsedTime(fixtureStart);
            output.WriteLine($"FirstFixtureReadMs={fixtureRead.TotalMilliseconds:F2}");
            var expected = source.ReplaceLineEndings("\n").TrimEnd('\n');
            var reader = new NativeSparseCheckoutReader();
            var allocatedBefore = GC.GetTotalAllocatedBytes(precise: true);
            var startedAt = Stopwatch.GetTimestamp();

            var state = await reader.ReadAsync(directory.FullName, CancellationToken.None);

            var elapsed = Stopwatch.GetElapsedTime(startedAt);
            var allocated = GC.GetTotalAllocatedBytes(true) - allocatedBefore;
            output.WriteLine($"ElapsedMs={elapsed.TotalMilliseconds:F2}; AllocatedBytes={allocated:N0}");
            Assert.True(state.Enabled);
            Assert.False(state.ConeMode);
            Assert.Equal(100_000, state.PatternCount);
            Assert.Equal(expected, state.PatternText);
            Assert.StartsWith("/src/module-000000/**\n", state.PatternText);
            Assert.EndsWith("/src/module-099999/**", state.PatternText);
            Assert.True(elapsed < TimeSpan.FromMilliseconds(50), $"Read took {elapsed}.");
            Assert.True(allocated < 8_000_000, $"Read allocated {allocated:N0} bytes.");

            var serializeAllocatedBefore = GC.GetTotalAllocatedBytes(precise: true);
            var serializeStartedAt = Stopwatch.GetTimestamp();
            var compact = SparseCheckoutPayloadCompactor.CompactIfUseful(state);
            var json = JsonSerializer.Serialize(
                compact,
                SparseCheckoutJsonSerializerContext.Default.SparseCheckoutState);
            var serializeElapsed = Stopwatch.GetElapsedTime(serializeStartedAt);
            var serializeAllocated = GC.GetTotalAllocatedBytes(true) - serializeAllocatedBefore;
            output.WriteLine(
                $"SerializeMs={serializeElapsed.TotalMilliseconds:F2}; " +
                $"SerializeAllocatedBytes={serializeAllocated:N0}; PayloadChars={json.Length:N0}");
            Assert.Empty(compact.PatternText);
            Assert.True(json.Length < 500_000, $"Payload retained {json.Length:N0} characters.");
            Assert.True(serializeElapsed < TimeSpan.FromMilliseconds(50));
            Assert.True(serializeAllocated < 10_000_000);
        }
        finally
        {
            RepositoryTemplateLifetime.DeleteDirectory(directory);
        }
    }

    [Fact]
    public async Task ReadAsync_LargeUtf8PatternsStayWithinTheSameAllocationBudget()
    {
        var (directory, _) = Template.CreateCopy("lovelygit-sparse-utf8-");
        try
        {
            var file = Path.Combine(directory.FullName, ".git", "info", "sparse-checkout");
            var source = File.ReadAllText(file).Replace("module", "日本語", StringComparison.Ordinal);
            File.WriteAllText(file, source, Encoding.UTF8);
            var expected = source.ReplaceLineEndings("\n").TrimEnd('\n');
            var reader = new NativeSparseCheckoutReader();
            var allocatedBefore = GC.GetTotalAllocatedBytes(precise: true);
            var startedAt = Stopwatch.GetTimestamp();

            var state = await reader.ReadAsync(directory.FullName, CancellationToken.None);

            var elapsed = Stopwatch.GetElapsedTime(startedAt);
            var allocated = GC.GetTotalAllocatedBytes(precise: true) - allocatedBefore;
            output.WriteLine($"ElapsedMs={elapsed.TotalMilliseconds:F2}; AllocatedBytes={allocated:N0}");
            Assert.True(state.Enabled);
            Assert.False(state.ConeMode);
            Assert.Equal(100_000, state.PatternCount);
            Assert.Equal(expected, state.PatternText);
            Assert.True(allocated < 8_000_000, $"Read allocated {allocated:N0} bytes.");
        }
        finally
        {
            RepositoryTemplateLifetime.DeleteDirectory(directory);
        }
    }

    private static bool InitializeTemplate(DirectoryInfo directory)
    {
        InitializedRepositoryTemplate.CopyInto(directory, "master");
        EnableSparseCheckoutAsync(directory.FullName, 100_000).GetAwaiter().GetResult();
        return true;
    }

    private static async Task EnableSparseCheckoutAsync(string repositoryPath, int count)
    {
        var gitDirectory = Path.Combine(repositoryPath, ".git");
        await File.AppendAllTextAsync(
            Path.Combine(gitDirectory, "config"),
            "\n[core]\n\tsparseCheckout = true\n\tsparseCheckoutCone = false\n");
        var infoDirectory = Directory.CreateDirectory(Path.Combine(gitDirectory, "info"));
        await using var stream = new FileStream(
            Path.Combine(infoDirectory.FullName, "sparse-checkout"), FileMode.Create, FileAccess.Write);
        await using var writer = new StreamWriter(stream, Encoding.UTF8);
        for (var index = 0; index < count; index++)
        {
            await writer.WriteLineAsync($"/src/module-{index:D6}/**");
        }
    }
}
