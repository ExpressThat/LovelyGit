using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Packs;
using LovelyGit.Tests.Git.WorkingTree;

namespace LovelyGit.Tests.Git.LovelyFastGitParser;

public sealed class RandomAccessPackStreamTests
{
    [Fact]
    public void ReadByte_LookaheadPreservesPositionAndSequentialReads()
    {
        using var directory = TemporaryDirectory.Create("lovelygit-pack-stream-");
        var path = WriteFixture(directory.Path, 512);
        using var handle = File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var stream = new RandomAccessPackStream(handle, 37);

        Assert.Equal(37, stream.Position);
        Assert.Equal(37, stream.ReadByte());
        Assert.Equal(38, stream.Position);

        Span<byte> buffered = stackalloc byte[200];
        var bufferedCount = stream.Read(buffered);
        Assert.Equal(127, bufferedCount);
        Assert.Equal(Expected(38, bufferedCount), buffered[..bufferedCount].ToArray());
        Assert.Equal(165, stream.Position);

        Span<byte> direct = stackalloc byte[200];
        Assert.Equal(direct.Length, stream.Read(direct));
        Assert.Equal(Expected(165, direct.Length), direct.ToArray());
        Assert.Equal(365, stream.Position);
    }

    [Fact]
    public async Task ReadAsync_ConsumesLookaheadAndHonorsCancellation()
    {
        using var directory = TemporaryDirectory.Create("lovelygit-pack-stream-async-");
        var path = WriteFixture(directory.Path, 256);
        using var handle = File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var stream = new RandomAccessPackStream(handle, 10);
        Assert.Equal(10, stream.ReadByte());

        var destination = new byte[20];
        await stream.ReadExactlyAsync(destination);
        Assert.Equal(Expected(11, 20), destination);
        Assert.Equal(31, stream.Position);

        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await stream.ReadExactlyAsync(destination, cancellation.Token));
        Assert.Equal(31, stream.Position);
    }

    [Fact]
    public void ReadByte_StopsAtEndWithoutOwningHandle()
    {
        using var directory = TemporaryDirectory.Create("lovelygit-pack-stream-end-");
        var path = WriteFixture(directory.Path, 50);
        using var handle = File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        using (var stream = new RandomAccessPackStream(handle, 49))
        {
            Assert.Equal(49, stream.ReadByte());
            Assert.Equal(-1, stream.ReadByte());
            Assert.Equal(50, stream.Position);
        }

        Span<byte> last = stackalloc byte[1];
        Assert.Equal(1, RandomAccess.Read(handle, last, 49));
        Assert.Equal(49, last[0]);
    }

    [Fact]
    public void Rent_ReusesThreadStreamAndResetsLookahead()
    {
        using var directory = TemporaryDirectory.Create("lovelygit-pack-stream-pool-");
        var path = WriteFixture(directory.Path, 512);
        using var handle = File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        var first = RandomAccessPackStream.Rent(handle, 20);
        Assert.Equal(20, first.ReadByte());
        first.Dispose();

        var second = RandomAccessPackStream.Rent(handle, 300);
        try
        {
            Assert.Same(first, second);
            Assert.Equal(300, second.Position);
            Assert.Equal(44, second.ReadByte());
        }
        finally
        {
            second.Dispose();
        }
    }

    private static string WriteFixture(string directory, int length)
    {
        var path = Path.Combine(directory, "pack.bin");
        File.WriteAllBytes(path, Expected(0, length));
        return path;
    }

    private static byte[] Expected(int start, int length) =>
        Enumerable.Range(start, length).Select(static value => (byte)value).ToArray();
}
