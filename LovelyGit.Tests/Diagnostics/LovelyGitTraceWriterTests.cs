using System.Text;
using ExpressThat.LovelyGit.Services.Diagnostics;

namespace LovelyGit.Tests.Diagnostics;

public sealed class LovelyGitTraceWriterTests
{
    [Fact]
    public void WriteLine_FlushesImmediatelyWithoutAByteOrderMark()
    {
        using var stream = new MemoryStream();
        using var writer = new LovelyGitTraceWriter(stream);

        writer.WriteLine("first");

        Assert.Equal(
            $"first{Environment.NewLine}",
            Encoding.UTF8.GetString(stream.ToArray()));
    }

    [Fact]
    public void WriteLine_AppendsEveryMessageToTheSameStream()
    {
        using var stream = new MemoryStream();
        using var writer = new LovelyGitTraceWriter(stream);

        writer.WriteLine("first");
        writer.WriteLine("second");

        Assert.Equal(
            $"first{Environment.NewLine}second{Environment.NewLine}",
            Encoding.UTF8.GetString(stream.ToArray()));
    }

    [Fact]
    public void Open_AppendsAndKeepsTheTraceReadableWhileOpen()
    {
        var path = Path.Combine(
            Path.GetTempPath(),
            $"lovelygit-trace-{Guid.NewGuid():N}.log");
        try
        {
            using (var writer = LovelyGitTraceWriter.Open(path))
            {
                writer.WriteLine("first");
                Assert.Equal($"first{Environment.NewLine}", ReadShared(path));
            }

            using (var writer = LovelyGitTraceWriter.Open(path))
            {
                writer.WriteLine("second");
            }

            Assert.Equal(
                $"first{Environment.NewLine}second{Environment.NewLine}",
                File.ReadAllText(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static string ReadShared(string path)
    {
        using var stream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }
}
