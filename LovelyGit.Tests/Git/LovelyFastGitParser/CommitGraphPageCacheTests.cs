using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.CommitGraph;
using LovelyGit.Tests.Git.WorkingTree;

namespace LovelyGit.Tests.Git.LovelyFastGitParser;

public sealed class CommitGraphPageCacheTests
{
    private const int Page = CommitGraphPageCache.PageSize;

    [Fact]
    public void ShortReadsStayDirectAndLongWalksKeepOffsetsAndLayersSeparate()
    {
        using var folder = TemporaryDirectory.Create("lovelygit-graph-pages-");
        using var first = CreateFile(folder.Path, "first", Page + 63, 0x21);
        using var other = CreateFile(folder.Path, "other", Page + 63, 0x78);
        using var cache = new CommitGraphPageCache();
        var record = new byte[48];
        for (var read = 0; read < 16; read++)
            cache.Read(first.SafeFileHandle, first.Length, record, read);
        Assert.Equal(0, cache.Count);

        for (var read = 0; read < 128; read++)
        {
            cache.Read(first.SafeFileHandle, first.Length, record, 56);
            AssertBytes(record, 56, 0x21);
        }
        Assert.Equal(1, cache.Count);
        cache.Read(other.SafeFileHandle, other.Length, record, 56);
        AssertBytes(record, 56, 0x78);
        Assert.Equal(2, cache.Count);
        cache.Read(first.SafeFileHandle, first.Length, record, Page - 3);
        AssertBytes(record, Page - 3, 0x21);
        cache.Read(first.SafeFileHandle, first.Length, record, Page + 15);
        AssertBytes(record, Page + 15, 0x21);
        Assert.Equal(3, cache.Count);
        Assert.Throws<EndOfStreamException>(() => cache.Read(first.SafeFileHandle, first.Length, record, Page + 16));
        Assert.Throws<EndOfStreamException>(() => cache.Read(first.SafeFileHandle, first.Length, record, -1));
    }

    [Fact]
    public void ReachingTheBudgetKeepsReadingWithoutRetainingMorePages()
    {
        using var folder = TemporaryDirectory.Create("lovelygit-graph-limit-");
        const int pages = CommitGraphPageCache.MaximumPages;
        using var file = CreateFile(folder.Path, "history", (pages + 3) * Page, 0x09);
        using var cache = new CommitGraphPageCache();
        var record = new byte[36];
        for (var read = 0; read < 128; read++)
            cache.Read(file.SafeFileHandle, file.Length, record, 0);
        for (var i = 0; i < pages + 3; i++)
        {
            var offset = i * Page + 31;
            cache.Read(file.SafeFileHandle, file.Length, record, offset);
            AssertBytes(record, offset, 0x09);
        }
        Assert.Equal(pages, cache.Count);
        Assert.True(cache.Count * Page <= 2 * 1024 * 1024);
        cache.Dispose();
        Assert.Equal(0, cache.Count);
        Assert.Throws<ObjectDisposedException>(() => cache.Read(file.SafeFileHandle, file.Length, record, 0));
    }

    [Fact]
    public void FailedPageFillNeverExposesPartialOrPooledBytes()
    {
        using var folder = TemporaryDirectory.Create("lovelygit-graph-short-");
        using var file = CreateFile(folder.Path, "graph", Page + 48, 0x10);
        using var cache = new CommitGraphPageCache();
        var record = new byte[20];
        var length = file.Length;
        for (var read = 0; read < 128; read++)
            cache.Read(file.SafeFileHandle, length, record, 0);
        file.SetLength(Page + 4);
        Assert.Throws<EndOfStreamException>(() => cache.Read(file.SafeFileHandle, length, record, Page));
        Assert.Equal(1, cache.Count);
        file.SetLength(length);
        cache.Read(file.SafeFileHandle, length, record, Page);
        AssertBytes(record[..4], Page, 0x10);
        Assert.Equal(new byte[16], record[4..]);
    }

    private static FileStream CreateFile(string root, string name, int length, int seed)
    {
        var path = Path.Combine(root, name);
        var bytes = new byte[length];
        for (var i = 0; i < length; i++) bytes[i] = (byte)((seed + i) % 251);
        File.WriteAllBytes(path, bytes);
        return File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.Read);
    }

    private static void AssertBytes(byte[] bytes, int offset, int seed)
    {
        for (var i = 0; i < bytes.Length; i++)
            Assert.Equal((byte)((seed + offset + i) % 251), bytes[i]);
    }
}
