using System.Security.Cryptography;
using System.Text;
using ExpressThat.LovelyGit.Services.Dialogs;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Refs;

namespace ExpressThat.LovelyGit.Services.Git.Patches;

internal sealed class PatchPreviewService
{
    private readonly IOpenFilePicker _filePicker;

    public PatchPreviewService(IOpenFilePicker filePicker)
    {
        _filePicker = filePicker;
    }

    public async Task<PatchPreviewResponse> ChooseAndReadAsync(
        CancellationToken cancellationToken, GitRepositoryPaths? checkout = null)
    {
        cancellationToken.ThrowIfCancellationRequested();
        GitHeadState? initialHead = checkout == null
            ? null
            : await PatchReview.HeadAsync(checkout, cancellationToken).ConfigureAwait(false);
        var path = await _filePicker
            .PickOpenFileAsync("Choose patch to apply", ["patch", "diff"], cancellationToken)
            .ConfigureAwait(false);
        return path == null
            ? new PatchPreviewResponse()
            : await ReadAsync(path, cancellationToken, checkout, initialHead).ConfigureAwait(false);
    }

    internal static async Task<PatchPreviewResponse> ReadAsync(
        string path,
        CancellationToken cancellationToken,
        GitRepositoryPaths? checkout = null,
        GitHeadState? initialHead = null)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var stream = PatchReview.Open(path);
        var response = new PatchPreviewResponse
        {
            Selected = true,
            Path = stream.Name,
            FileName = Path.GetFileName(stream.Name),
        };
        using var sha = SHA256.Create();
        using var input = new CryptoStream(stream, sha, CryptoStreamMode.Read);
        using var reader = new StreamReader(input, Encoding.UTF8, detectEncodingFromByteOrderMarks: true,
            bufferSize: 32 * 1024);
        await PatchPreviewParser.ParseAsync(reader, response, cancellationToken).ConfigureAwait(false);
        if (response.Files.Count == 0)
        {
            throw new InvalidOperationException("The selected file does not contain a unified Git patch.");
        }

        if (checkout != null)
        {
            var head = await PatchReview.HeadAsync(checkout, cancellationToken).ConfigureAwait(false);
            if (initialHead.HasValue && initialHead.Value != head)
                throw new InvalidOperationException(PatchReview.Changed);
            response.ReviewId = PatchReview.Id(checkout, head, stream.Name, sha.Hash!);
        }
        return response;
    }
}
