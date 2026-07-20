using ExpressThat.LovelyGit.Services.Dialogs;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.CommitGraph;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

namespace LovelyGit.Tests.Git.CommitGraph;

public sealed class CommitPatchSeriesServiceTests
{
    [Fact]
    public async Task GetAsync_EmitsApplicableSeriesWithTrailingBlankContext()
    {
        using var repository = SeriesRepository.Create();
        var hashes = repository.Seed(
            new GitTestCommit(
                "2024-01-01T00:00:01Z", "base", Path: "story.txt", Content: "base\n\n"),
            new GitTestCommit(
                "2024-01-01T00:00:02Z",
                "chapter one",
                Path: "story.txt",
                Content: "base\none\n\n"),
            new GitTestCommit(
                "2024-01-01T00:00:03Z",
                "chapter two",
                Path: "story.txt",
                Content: "base\none\ntwo\n\n"));
        var service = new CommitPatchSeriesService(new CommitPatchService());

        var response = await service.GetAsync(
            repository.Path,
            [GitObjectId.Parse(hashes[1]), GitObjectId.Parse(hashes[2])],
            CancellationToken.None);

        Assert.Equal(2, response.CommitCount);
        Assert.False(response.IsTruncated);
        Assert.False(response.HasUnsupportedBinaryChanges);
        Assert.True(response.Patch.IndexOf("[PATCH 1/2] chapter one", StringComparison.Ordinal) <
                    response.Patch.IndexOf("[PATCH 2/2] chapter two", StringComparison.Ordinal));
        repository.AssertSeriesApplies(response.Patch, ["chapter two", "chapter one"]);
    }

    [Fact]
    public async Task GetAsync_BinaryCommitMarksSeriesUnsafe()
    {
        using var repository = SeriesRepository.Create();
        var hash = Assert.Single(repository.Seed(new GitTestCommit(
            "2024-01-01T00:00:01Z",
            "binary",
            Path: "image.bin",
            Content: "\0\u0001\u0002")));

        var response = await new CommitPatchSeriesService(new CommitPatchService()).GetAsync(
            repository.Path,
            [GitObjectId.Parse(hash)],
            CancellationToken.None);

        Assert.True(response.HasUnsupportedBinaryChanges);
        Assert.Throws<InvalidOperationException>(() =>
            CommitPatchSeriesValidation.ThrowIfUnsafe(response));
    }

    [Fact]
    public async Task GetAsync_CancelledBeforeReadDoesNotProduceOutput()
    {
        var missingPath = Path.Combine(Path.GetTempPath(), $"lovelygit-cancelled-{Guid.NewGuid():N}");
        var commitId = GitObjectId.Parse("0000000000000000000000000000000000000000");
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new CommitPatchSeriesService(new CommitPatchService()).GetAsync(
                missingPath,
                [commitId],
                cancellation.Token));
        Assert.False(Directory.Exists(missingPath));
    }

    [Fact]
    public async Task ExportAsync_CancelledPickerLeavesDiskUntouched()
    {
        var missingPath = Path.Combine(Path.GetTempPath(), $"lovelygit-cancelled-{Guid.NewGuid():N}");
        var commitId = GitObjectId.Parse("0000000000000000000000000000000000000000");
        var picker = new StubPicker(null);
        var service = new CommitPatchSeriesExportService(
            new CommitPatchSeriesService(new CommitPatchService()), picker);

        var response = await service.ExportAsync(
            missingPath,
            [commitId],
            CancellationToken.None);

        Assert.False(response.Saved);
        Assert.False(Directory.Exists(missingPath));
        Assert.Equal("Save commit patch series", picker.Title);
    }

    [Fact]
    public async Task ExportAsync_CancelledBeforePickerDoesNotPromptOrReadRepository()
    {
        var picker = new StubPicker(null);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new CommitPatchSeriesExportService(
                new CommitPatchSeriesService(new CommitPatchService()),
                picker).ExportAsync(
                    "missing-repository",
                    [GitObjectId.Parse("0000000000000000000000000000000000000000")],
                    cancellation.Token));

        Assert.Null(picker.Title);
    }

    private sealed class StubPicker(string? result) : ISaveFilePicker
    {
        public string? Title { get; private set; }

        public Task<string?> PickSaveFileAsync(
            string title,
            string suggestedFileName,
            IReadOnlyList<string> extensions,
            CancellationToken cancellationToken)
        {
            Title = title;
            Assert.Equal("1-commit-series.patch", suggestedFileName);
            Assert.Equal(["patch", "diff"], extensions);
            return Task.FromResult(result);
        }
    }

    private sealed class SeriesRepository : IDisposable
    {
        private readonly DirectoryInfo _directory;
        private readonly GitCliService _git = new();
        private readonly string _baseHash;

        private SeriesRepository(DirectoryInfo directory, string baseHash)
        {
            _directory = directory;
            _baseHash = baseHash;
            Path = directory.FullName;
        }

        public string Path { get; }

        public static SeriesRepository Create()
        {
            var directory = Directory.CreateTempSubdirectory("lovelygit-patch-series-");
            var baseHash = InitializedRepositoryTemplate.CopyInto(directory, "master");
            return new SeriesRepository(directory, baseHash);
        }

        public IReadOnlyList<string> Seed(params GitTestCommit[] commits)
        {
            var hashes = GitFastImportFixtureSeeder.SeedLinearCommitsAsync(
                    Path,
                    "refs/heads/master",
                    _baseHash,
                    commits)
                .GetAwaiter().GetResult();
            Run(["reset", "--hard"]);
            return hashes;
        }

        public void AssertSeriesApplies(string patch, string[] expectedSubjects)
        {
            var patchPath = System.IO.Path.Combine(Path, "series.patch");
            File.WriteAllText(patchPath, patch);
            Run(["checkout", "--detach", "HEAD~2"]);
            Run(["am", patchPath]);
            var subjects = Run(["log", $"-{expectedSubjects.Length}", "--format=%s"])
                .StandardOutput.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            Assert.Equal(expectedSubjects, subjects);
        }

        private CliWrap.Buffered.BufferedCommandResult Run(IReadOnlyList<string> args) =>
            _git.ExecuteBufferedAsync(args, Path).GetAwaiter().GetResult();

        public void Dispose() => RepositoryTemplateLifetime.DeleteDirectory(_directory);
    }
}
