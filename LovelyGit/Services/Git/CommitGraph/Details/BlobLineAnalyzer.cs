using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

namespace ExpressThat.LovelyGit.Services.Git.CommitGraph.Details;

internal sealed partial class BlobLineAnalyzer
{
    private readonly LovelyGitRepository _repository;

    public BlobLineAnalyzer(LovelyGitRepository repository)
    {
        _repository = repository;
    }

    public async ValueTask<BlobAnalysis> AnalyzeAsync(
        GitTreeFile file,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (file.Mode == "160000") return new BlobAnalysis(true, []);
        var blob = await ReadBlobBytesAsync(file, cancellationToken).ConfigureAwait(false);
        return IsBinary(blob)
            ? new BlobAnalysis(true, [])
            : new BlobAnalysis(false, BuildLineFingerprints(blob));
    }

    public async ValueTask<BlobLineSummary> SummarizeAsync(
        GitTreeFile file,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (file.Mode == "160000") return new BlobLineSummary(true, 0);
        var blob = await ReadBlobBytesAsync(file, cancellationToken).ConfigureAwait(false);
        return Summarize(blob);
    }

    public async ValueTask<BlobText> ReadTextAsync(
        GitTreeFile file,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        // A gitlink names a commit in a different repository, never a local blob.
        if (file.Mode == "160000") return new BlobText(true, string.Empty);
        var blob = await ReadBlobBytesAsync(file, cancellationToken).ConfigureAwait(false);
        return IsBinary(blob)
            ? new BlobText(true, string.Empty)
            : new BlobText(false, DecodeText(blob));
    }

    private static bool IsBinary(ReadOnlySpan<byte> bytes)
    {
        var length = Math.Min(bytes.Length, 8000);
        for (var i = 0; i < length; i++)
        {
            if (bytes[i] == 0)
            {
                return true;
            }
        }

        return false;
    }

    internal static BlobLineSummary Summarize(ReadOnlySpan<byte> bytes)
    {
        if (IsBinary(bytes))
        {
            return new BlobLineSummary(IsBinary: true, LineCount: 0);
        }

        var lineCount = 0;
        foreach (var value in bytes)
        {
            if (value == (byte)'\n')
            {
                lineCount++;
            }
        }

        if (bytes.Length > 0 && bytes[^1] != (byte)'\n')
        {
            lineCount++;
        }

        return new BlobLineSummary(IsBinary: false, LineCount: lineCount);
    }

    private async ValueTask<byte[]> ReadBlobBytesAsync(
        GitTreeFile file,
        CancellationToken cancellationToken)
    {
        try
        {
            return await _repository
                .ReadBlobWithoutCachingAsync(file.ObjectId, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw new BlobReadException(file.ObjectId, error);
        }
    }

    private static string DecodeText(byte[] bytes)
    {
        return System.Text.Encoding.UTF8.GetString(bytes);
    }

}

internal readonly record struct LineFingerprint(ulong Hash, int Length);

internal readonly record struct BlobAnalysis(bool IsBinary, LineFingerprint[] Lines);

internal readonly record struct BlobLineSummary(bool IsBinary, int LineCount);

internal sealed record BlobText(bool IsBinary, string Text);

internal sealed class BlobReadException(GitObjectId id, Exception inner)
    : IOException($"Cannot read Git object {id}. Check that the repository is available and complete, then retry.", inner);
