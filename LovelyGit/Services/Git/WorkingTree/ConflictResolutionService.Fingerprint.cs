using System.Buffers;
using System.Security.Cryptography;
using System.Text;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

namespace ExpressThat.LovelyGit.Services.Git.WorkingTree;

internal sealed partial class ConflictResolutionService
{
    internal static async Task<string> FingerprintAsync(string path, CancellationToken cancellationToken)
    {
        if (!File.Exists(path))
        {
            return "missing";
        }

        await using var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = ArrayPool<byte>.Shared.Rent(64 * 1024);
        try
        {
            int count;
            while ((count = await stream.ReadAsync(buffer.AsMemory(), cancellationToken).ConfigureAwait(false)) > 0)
                hash.AppendData(buffer, 0, count);
            return Convert.ToHexString(hash.GetHashAndReset());
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    internal static async Task<string> ConflictFingerprintAsync(
        string path,
        IReadOnlyDictionary<int, GitIndexEntry> entries,
        CancellationToken cancellationToken)
    {
        var worktreeFingerprint = await FingerprintAsync(path, cancellationToken).ConfigureAwait(false);
        return ConflictFingerprint(worktreeFingerprint, entries);
    }

    private static string ConflictFingerprint(
        string worktreeFingerprint,
        IReadOnlyDictionary<int, GitIndexEntry> entries)
    {
        var descriptor = string.Join(
            ';',
            entries.OrderBy(entry => entry.Key).Select(entry => $"{entry.Key}:{entry.Value.Mode}:{entry.Value.ObjectId}"));
        return Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes($"{worktreeFingerprint}|{descriptor}")));
    }
}
