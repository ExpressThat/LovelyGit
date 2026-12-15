using System.IO.Compression;
using ExpressThat.LovelyGit.Services.Git.CommitGraph.Models;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using ExpressThat.LovelyGit.Services.Git.WorkingTree.Models;
using Xunit.Abstractions;

namespace LovelyGit.Tests.Git.WorkingTree;

public sealed class WorkingTreeDiffReadTests
{
    [Fact]
    public async Task MissingUntrackedFileCanBeRestoredAndRetried()
    {
        using var root = Create();
        var service = new WorkingTreeChangeService();
        var path = Path.Combine(root.Path, "sample.dat");
        File.WriteAllText(path, "before");
        Assert.False((await ReadAsync(service, root)).IsBinary);
        File.Delete(path);

        var missing = await Assert.ThrowsAsync<FileNotFoundException>(() => ReadAsync(service, root));
        Assert.Equal(path, missing.FileName);
        Assert.False(File.Exists(path));

        File.WriteAllText(path, "after");
        var retry = await ReadAsync(service, root);
        Assert.False(retry.IsBinary);
        Assert.Equal("after", Assert.Single(retry.Lines).Text);
    }

    [Fact]
    public async Task ExclusiveLockDoesNotMasqueradeAsBinaryOrChangeTheFile()
    {
        using var root = Create();
        var service = new WorkingTreeChangeService();
        var path = Path.Combine(root.Path, "sample.dat");
        File.WriteAllText(path, "unchanged");
        using (File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            var failure = await Assert.ThrowsAnyAsync<IOException>(() => ReadAsync(service, root));
            Assert.Contains("sample.dat", failure.Message);
        }

        Assert.Equal("unchanged", File.ReadAllText(path));
        Assert.Equal("unchanged", Assert.Single((await ReadAsync(service, root)).Lines).Text);
    }

    [Theory]
    [InlineData("../outside")]
    [InlineData("child/../sample.dat")]
    public async Task RejectsParentSegmentsBeforeRepositoryDiscovery(string path)
    {
        using var root = TemporaryDirectory.Create("lovelygit-invalid-diff-");
        var service = new WorkingTreeChangeService();
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.GetFileDiffAsync(
            root.Path, path, WorkingTreeChangeGroup.Untracked, CommitDiffViewMode.Combined, false, default));
        Assert.Empty(Directory.EnumerateFileSystemEntries(root.Path));
    }

    [Theory]
    [InlineData(7999, true)]
    [InlineData(8000, false)]
    public async Task LargeFileProbeKeepsTheExactBinaryBoundaryAndAllTextBytes(int offset, bool binary)
    {
        using var root = Create();
        var bytes = new byte[1_100_000];
        Array.Fill(bytes, (byte)'B');
        bytes[0] = (byte)'A';
        bytes[offset] = 0;
        bytes[^1] = (byte)'Z';
        File.WriteAllBytes(Path.Combine(root.Path, "sample.dat"), bytes);
        var response = await ReadAsync(new WorkingTreeChangeService(), root);
        Assert.Equal(binary, response.IsBinary);
        if (binary)
        {
            Assert.Null(response.VirtualTextGzipBase64);
            return;
        }

        using var compressed = new MemoryStream(Convert.FromBase64String(response.VirtualTextGzipBase64));
        using var gzip = new GZipStream(compressed, CompressionMode.Decompress);
        using var decoded = new MemoryStream();
        gzip.CopyTo(decoded);
        Assert.True(bytes.AsSpan().SequenceEqual(decoded.ToArray()));
    }

    internal static TemporaryDirectory Create()
    {
        var root = TemporaryDirectory.Create("lovelygit-read-diff-");
        InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(root.Path));
        return root;
    }

    internal static Task<CommitFileDiffResponse> ReadAsync(WorkingTreeChangeService service, TemporaryDirectory root) =>
        service.GetFileDiffAsync(root.Path, "sample.dat", WorkingTreeChangeGroup.Untracked,
            CommitDiffViewMode.Combined, false, default);
}

[Collection(PerformanceTestCollection.Name)]
public sealed class WorkingTreeDiffReadPerformanceTests(ITestOutputHelper output)
{
    [Fact]
    public async Task LargeBinaryDiffOnlyNeedsTheHeader()
    {
        using var root = WorkingTreeDiffReadTests.Create();
        var path = Path.Combine(root.Path, "sample.dat");
        using (var file = File.Create(path)) file.SetLength(8 * 1024 * 1024);
        var service = new WorkingTreeChangeService();
        await WorkingTreeDiffReadTests.ReadAsync(service, root);
        var start = GC.GetTotalAllocatedBytes(precise: true);
        var response = await WorkingTreeDiffReadTests.ReadAsync(service, root);
        var allocated = GC.GetTotalAllocatedBytes(precise: true) - start;
        output.WriteLine($"AllocatedBytes={allocated:N0}");
        Assert.True(response.IsBinary);
        Assert.True(response.HasDifferences);
        Assert.Equal("Added", response.Status);
        Assert.Empty(response.Lines);
        Assert.True(allocated < 1_000_000, $"Binary diff allocated {allocated:N0} bytes.");
    }
}
