using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

namespace LovelyGit.Tests.Git.LovelyFastGitParser;

public sealed class PooledTextLineReaderTests
{
    [Fact]
    public async Task ReadOnWorkerAsync_PreservesCrLfAndMissingFinalNewlineBoundaries()
    {
        var path = CreateFile("first\r\nsecond line without newline");
        try
        {
            var lines = new List<string>();

            await PooledTextLineReader.ReadOnWorkerAsync(
                path,
                lines,
                static (line, state) => state.Add(line.ToString()),
                CancellationToken.None,
                bufferSize: 4);

            Assert.Equal(["first", "second line without newline"], lines);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task ReadOnWorkerAsync_CancellationStopsBeforeTheNextLine()
    {
        var path = CreateFile("first\nsecond\nthird\n");
        using var cancellation = new CancellationTokenSource();
        var state = new CancellationState(cancellation);
        try
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                PooledTextLineReader.ReadOnWorkerAsync(
                    path,
                    state,
                    static (line, target) =>
                    {
                        target.Lines.Add(line.ToString());
                        target.Cancellation.Cancel();
                    },
                    cancellation.Token,
                    bufferSize: 4));

            Assert.Equal(["first"], state.Lines);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task ReadOnWorkerAsync_PreCancellationDoesNotOpenThePath()
    {
        var path = Path.Combine(Path.GetTempPath(), $"missing-{Guid.NewGuid():N}.txt");
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            PooledTextLineReader.ReadOnWorkerAsync(
                path,
                new List<string>(),
                static (line, state) => state.Add(line.ToString()),
                cancellation.Token));

        Assert.False(File.Exists(path));
    }

    [Fact]
    public void ReadOnWorkerAsync_RejectsInvalidBufferBeforeOpeningThePath()
    {
        var path = Path.Combine(Path.GetTempPath(), $"missing-{Guid.NewGuid():N}.txt");

        Assert.Throws<ArgumentOutOfRangeException>(() =>
        {
            _ = PooledTextLineReader.ReadOnWorkerAsync(
                    path,
                    new List<string>(),
                    static (line, state) => state.Add(line.ToString()),
                    CancellationToken.None,
                    bufferSize: 0);
        });

        Assert.False(File.Exists(path));
    }

    private static string CreateFile(string content)
    {
        var path = Path.Combine(Path.GetTempPath(), $"lovelygit-lines-{Guid.NewGuid():N}.txt");
        File.WriteAllText(path, content);
        return path;
    }

    private sealed class CancellationState(CancellationTokenSource cancellation)
    {
        public CancellationTokenSource Cancellation { get; } = cancellation;
        public List<string> Lines { get; } = [];
    }
}
