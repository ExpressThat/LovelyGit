using System.Security.Cryptography;
using System.Text;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Refs;

namespace ExpressThat.LovelyGit.Services.Git.Patches;

internal static class PatchReview
{
    private const int MaxPatchBytes = 20 * 1024 * 1024;
    internal const string Changed = "The patch or checkout changed. Choose the file again and review it before applying.";

    internal static FileStream Open(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException("The selected patch no longer exists.", path);

        var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        try
        {
            if (stream.Length > MaxPatchBytes)
                throw new InvalidOperationException("Patch files larger than 20 MB are not supported.");
            return stream;
        }
        catch
        {
            stream.Dispose();
            throw;
        }
    }

    internal static async Task<GitHeadState> HeadAsync(GitRepositoryPaths checkout, CancellationToken token)
    {
        var format = await GitRepositoryDiscovery.ReadObjectFormatAsync(checkout.GitDirectory, token)
            .ConfigureAwait(false);
        return await GitHeadReader.ReadAsync(checkout.WorktreeGitDirectory, checkout.GitDirectory, format, token)
            .ConfigureAwait(false);
    }

    internal static string Id(
        GitRepositoryPaths checkout, GitHeadState head, string patchPath, ReadOnlySpan<byte> digest)
    {
        Span<char> identity = stackalloc char[DirectoryIdentity.CheckoutWidth];
        var length = DirectoryIdentity.CaptureCheckout(checkout, identity);
        if (length == 0) throw new InvalidOperationException("Could not verify the patch destination.");

        // The review is stateless. Keep paths and native filesystem IDs out of the token.
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(digest);
        hash.AppendData(Encoding.UTF8.GetBytes(checkout.WorkTreeDirectory));
        hash.AppendData([0]);
        hash.AppendData(Encoding.UTF8.GetBytes(head.ReviewReference));
        hash.AppendData([0]);
        if (head.Target is { } target) hash.AppendData(Encoding.UTF8.GetBytes(target.Value));
        hash.AppendData([0]);
        hash.AppendData(Encoding.UTF8.GetBytes(patchPath));
        hash.AppendData([0]);
        hash.AppendData(System.Runtime.InteropServices.MemoryMarshal.AsBytes(identity[..length]));
        return Convert.ToHexString(hash.GetHashAndReset());
    }

    internal static async Task<byte[]> ReadVerifiedAsync(
        ResolveSavedCheckout resolve, GitRepositoryPaths checkout,
        string patchPath, string reviewId, CancellationToken token)
    {
        byte[] snapshot;
        string fullPath;
        using (var stream = Open(patchPath))
        {
            fullPath = stream.Name;
            var length = stream.Length;
            if (length is <= 0 or > MaxPatchBytes) throw new InvalidOperationException(Changed);
            snapshot = GC.AllocateUninitializedArray<byte>((int)length);
            try
            {
                await stream.ReadExactlyAsync(snapshot, token).ConfigureAwait(false);
            }
            catch (EndOfStreamException error)
            {
                throw new InvalidOperationException(Changed, error);
            }

            if (stream.Length != length) throw new InvalidOperationException(Changed);
        }

        var digest = SHA256.HashData(snapshot);
        await resolve.RecheckAsync(checkout, token).ConfigureAwait(false);
        var head = await HeadAsync(checkout, token).ConfigureAwait(false);
        if (Id(checkout, head, fullPath, digest) != reviewId)
            throw new InvalidOperationException(Changed);
        return snapshot;
    }
}
