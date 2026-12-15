using System.Text;
using ExpressThat.LovelyGit.Services.Dialogs;
using ExpressThat.LovelyGit.Services.Git.Patches;

namespace LovelyGit.Tests.Git.Patches;

public sealed class PatchPreviewServiceTests
{
    [Fact]
    public async Task ReadAsync_StreamsFileSummariesAndLineCounts()
    {
        var path = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(path, PatchText);

            var preview = await PatchPreviewService.ReadAsync(path, CancellationToken.None);

            Assert.True(preview.Selected);
            Assert.Equal(Path.GetFullPath(path), preview.Path);
            Assert.Equal(2, preview.Files.Count);
            Assert.Collection(
                preview.Files,
                file =>
                {
                    Assert.Equal("first file.txt", file.Path);
                    Assert.Equal(1, file.Additions);
                    Assert.Equal(1, file.Deletions);
                },
                file =>
                {
                    Assert.Equal("new.txt", file.Path);
                    Assert.Equal(2, file.Additions);
                    Assert.Equal(0, file.Deletions);
                });
            Assert.Equal(3, preview.TotalAdditions);
            Assert.Equal(1, preview.TotalDeletions);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task ReadAsync_RejectsFilesWithoutUnifiedDiffHeaders()
    {
        var path = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(path, "not a patch\n");

            var exception = await Assert.ThrowsAsync<InvalidOperationException>(
                () => PatchPreviewService.ReadAsync(path, CancellationToken.None));

            Assert.Contains("unified Git patch", exception.Message);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task ReadAsync_HandlesBomCrLfLongLinesAndNoFinalNewline()
    {
        var path = Path.GetTempFileName();
        try
        {
            var longMetadata = new string('x', 20_000);
            var patch = $"metadata {longMetadata}\r\n--- a/file.txt\r\n+++ b/file.txt\r\n-old\r\n+new";
            await File.WriteAllTextAsync(path, patch, Encoding.Unicode);

            var preview = await PatchPreviewService.ReadAsync(path, CancellationToken.None);

            var file = Assert.Single(preview.Files);
            Assert.Equal("file.txt", file.Path);
            Assert.Equal(1, file.Additions);
            Assert.Equal(1, file.Deletions);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task ReadAsync_WhenCancelled_StopsWithoutReturningPartialPreview()
    {
        var path = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(path, PatchText);
            using var cancellation = new CancellationTokenSource();
            cancellation.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => PatchPreviewService.ReadAsync(path, cancellation.Token));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task ChooseAndReadAsync_PreCancelledDoesNotOpenPicker()
    {
        var picker = new StubOpenFilePicker();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new PatchPreviewService(picker).ChooseAndReadAsync(cancellation.Token));

        Assert.False(picker.Invoked);
    }

    [Fact]
    public async Task HunkTextCannotInventFileHeadersAndMailTrailersDoNotCountAsDeletions()
    {
        var path = Path.GetTempFileName();
        try
        {
            var patch = """
                --- a/guide.txt
                +++ b/guide.txt
                @@ -1,2 +1,3 @@
                 intro
                --- removed
                +++ inserted
                +end
                @@ -5 +6 @@
                -before
                +after
                --
                2.50.1
                """;
            await File.WriteAllTextAsync(path, patch);
            var preview = await PatchPreviewService.ReadAsync(path, default);
            var file = Assert.Single(preview.Files);
            Assert.Equal("guide.txt", file.Path);
            Assert.Equal(3, file.Additions);
            Assert.Equal(2, file.Deletions);
            Assert.Equal(3, preview.TotalAdditions);
            Assert.Equal(2, preview.TotalDeletions);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private sealed class StubOpenFilePicker : IOpenFilePicker
    {
        public bool Invoked { get; private set; }

        public Task<string?> PickOpenFileAsync(
            string title,
            IReadOnlyList<string> extensions,
            CancellationToken cancellationToken)
        {
            Invoked = true;
            return Task.FromResult<string?>(null);
        }
    }

    private const string PatchText = """
        diff --git a/first file.txt b/first file.txt
        --- a/first file.txt
        +++ b/first file.txt
        @@ -1 +1 @@
        -old
        +new
        diff --git a/new.txt b/new.txt
        --- /dev/null
        +++ b/new.txt
        @@ -0,0 +1,2 @@
        +one
        +two
        """;
}
