namespace ExpressThat.LovelyGit.Services.Git.WorkingTree;

internal sealed partial class WorkingTreeChangeService
{
    private const int BinaryProbeLength = 8000;

    internal static bool IsBinary(byte[] bytes) =>
        bytes.AsSpan(0, Math.Min(BinaryProbeLength, bytes.Length)).Contains((byte)0);

    // A null result means the prefix proved this file is binary. Status hashing
    // always needs the complete file, even when a diff would stop at the prefix.
    internal static async Task<byte[]?> ReadWorkingFileAsync(
        string path,
        bool stopOnBinary,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var file = new FileStream(
            path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete,
            bufferSize: 1, FileOptions.Asynchronous | FileOptions.SequentialScan);
        var length = file.Length;
        byte[] prefix = [];
        if (stopOnBinary && length >= 1024 * 1024)
        {
            prefix = new byte[BinaryProbeLength];
            await file.ReadExactlyAsync(prefix, cancellationToken).ConfigureAwait(false);
            if (IsBinary(prefix)) return null;
        }

        if (length > Array.MaxLength)
            throw new IOException($"File is too large to load into memory: {path}");

        var bytes = GC.AllocateUninitializedArray<byte>((int)length);
        prefix.CopyTo(bytes, 0);
        await file.ReadExactlyAsync(bytes.AsMemory(prefix.Length), cancellationToken).ConfigureAwait(false);
        if (file.Length != length)
            throw new IOException($"The file changed while being read. Try again: {path}");
        return bytes;
    }
}
