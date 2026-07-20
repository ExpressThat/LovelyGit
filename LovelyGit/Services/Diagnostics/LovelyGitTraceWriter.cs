using System.Text;

namespace ExpressThat.LovelyGit.Services.Diagnostics;

internal sealed class LovelyGitTraceWriter : IDisposable
{
    private const int BufferSize = 4 * 1024;
    private static readonly UTF8Encoding EncodingWithoutBom = new(false);
    private readonly StreamWriter writer;

    internal LovelyGitTraceWriter(Stream stream)
    {
        writer = new StreamWriter(
            stream,
            EncodingWithoutBom,
            BufferSize,
            leaveOpen: false)
        {
            AutoFlush = true,
        };
    }

    public static LovelyGitTraceWriter Open(string path)
    {
        return new LovelyGitTraceWriter(new FileStream(
            path,
            FileMode.Append,
            FileAccess.Write,
            FileShare.ReadWrite | FileShare.Delete,
            BufferSize,
            FileOptions.SequentialScan));
    }

    public void WriteLine(string message) => writer.WriteLine(message);

    public void Dispose() => writer.Dispose();
}
