using System.Text;
using ExpressThat.LovelyGit.Services.Git.Cli;

namespace LovelyGit.Tests.Git.Cli;

public sealed class GitPathspecTests
{
    [Fact]
    public async Task PreservesSeparatorsAndUnicodeWhenOnePathExceedsABatch()
    {
        string[] files = ["nested/🌳.txt", new string('δ', 35_000), "-name\t[]", "a\nb", "last"];
        using var output = new MemoryStream();
        await GitPathspecs.WriteNullTerminatedAsync(output, files, default);
        Assert.Equal(Encoding.UTF8.GetBytes(string.Join('\0', files) + '\0'), output.ToArray());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task StopsWritingOnCancellationAndCanRetry(bool beforeStart)
    {
        using var cancellation = new CancellationTokenSource();
        using var output = new CancelAfterWrite(cancellation);
        var paths = new[] { "first", new string('a', 40_000), "last" };
        if (beforeStart) cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            GitPathspecs.WriteNullTerminatedAsync(output, paths, cancellation.Token));
        Assert.Equal(beforeStart ? "" : "first\0", Encoding.UTF8.GetString(output.ToArray()));

        using var retry = new MemoryStream();
        await GitPathspecs.WriteNullTerminatedAsync(retry, paths, default);
        Assert.Equal(Encoding.UTF8.GetBytes(string.Join('\0', paths) + '\0'), retry.ToArray());
    }

    private sealed class CancelAfterWrite(CancellationTokenSource cancellation) : MemoryStream
    {
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            Write(buffer.Span);
            cancellation.Cancel();
            return ValueTask.CompletedTask;
        }
    }
}
