using System.Buffers.Binary;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Packs;
using LovelyGit.Tests.Git.WorkingTree;

namespace LovelyGit.Tests.Git.LovelyFastGitParser;

// CachedIndexBytes includes all open indexes and other tests' cached pages.
[Collection(PerformanceTestCollection.Name)]
public sealed class GitPackIndexPerformanceTests
{
    [Fact]
    public async Task TryFindOffset_LargeIndexUsesAllocationFreeDirectReads()
    {
        using var directory = TemporaryDirectory.Create("lovelygit-large-pack-index-");
        var indexPath = Path.Combine(directory.Path, "pack-large.idx");
        var header = new byte[8 + (256 * 4) + 20 + 4 + 4];
        header[0] = 0xff;
        header[1] = 0x74;
        header[2] = 0x4f;
        header[3] = 0x63;
        BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(4), 2);
        for (var index = 0; index < 256; index++)
            BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(8 + (index * 4)), 1);
        BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(header.Length - 4), 12);
        await using (var file = new FileStream(indexPath, FileMode.CreateNew, FileAccess.Write))
        {
            await file.WriteAsync(header);
            file.SetLength(129L * 1024 * 1024);
        }

        var cachedBefore = GitPackIndex.CachedIndexBytes;
        using var packIndex = await GitPackIndex.OpenAsync(
            indexPath,
            GitObjectFormat.Sha1,
            CancellationToken.None);

        var id = GitObjectId.Parse("0000000000000000000000000000000000000000");
        Assert.Equal(12, packIndex.TryFindOffset(id, CancellationToken.None));

        var before = GC.GetAllocatedBytesForCurrentThread();
        var offset = packIndex.TryFindOffset(id, CancellationToken.None);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(12, offset);
        Assert.Equal(0, allocated);
        Assert.Equal(cachedBefore, GitPackIndex.CachedIndexBytes);
    }
}
