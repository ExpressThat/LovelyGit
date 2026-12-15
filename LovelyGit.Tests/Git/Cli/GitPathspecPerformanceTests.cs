using System.Diagnostics;
using System.Text;
using ExpressThat.LovelyGit.Services.Git.Cli;
using Xunit.Abstractions;

namespace LovelyGit.Tests.Git.Cli;

[Collection(PerformanceTestCollection.Name)]
public sealed class GitPathspecPerformanceTests(ITestOutputHelper output)
{
    [Fact]
    public async Task LargeSelectionsUseBoundedWritesWithoutChangingPathBytes()
    {
        var paths = Enumerable.Range(0, 20_000).Select(i => $"folder/δ/report[{i}].txt").ToArray();
        var expected = Encoding.UTF8.GetBytes(string.Join('\0', paths) + '\0');
        using var stream = new CountingStream(expected.Length);
        var start = Stopwatch.GetTimestamp();
        await GitPathspecs.WriteNullTerminatedAsync(stream, paths, default);
        output.WriteLine($"Writes={stream.Writes}, bytes={stream.Length}, ms={Stopwatch.GetElapsedTime(start).TotalMilliseconds:F2}");
        Assert.Equal(expected, stream.ToArray());
        Assert.InRange(stream.Writes, 1, 40);
    }

    private sealed class CountingStream(int capacity) : MemoryStream(capacity)
    {
        public int Writes { get; private set; }

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            Writes++;
            return base.WriteAsync(buffer, cancellationToken);
        }
    }
}
