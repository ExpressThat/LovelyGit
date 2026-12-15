using System.Buffers;
using System.Security.Cryptography;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

namespace ExpressThat.LovelyGit.Services.Git.Cli;

// Config is commonly replaced atomically. Size and timestamps alone cannot
// distinguish two URLs, and keeping a handle open would hide the replacement.
internal readonly struct TransferConfigSnapshot(byte[] common, byte[] worktree)
{
    public static async ValueTask<TransferConfigSnapshot> ReadAsync(GitRepositoryPaths paths, CancellationToken token)
    {
        var shared = await HashAsync(Path.Combine(paths.GitDirectory, "config"), token).ConfigureAwait(false);
        var local = await HashAsync(Path.Combine(paths.WorktreeGitDirectory, "config.worktree"), token)
            .ConfigureAwait(false);
        return new TransferConfigSnapshot(shared, local);
    }

    public async ValueTask EnsureCurrentAsync(GitRepositoryPaths paths, CancellationToken token)
    {
        var current = await ReadAsync(paths, token).ConfigureAwait(false);
        if (!current.Matches(common, worktree))
            throw new InvalidOperationException(
                "Remote configuration changed. Open Manage remotes and review the destination before retrying.");
    }

    private bool Matches(byte[] shared, byte[] local) =>
        common.AsSpan().SequenceEqual(shared) && worktree.AsSpan().SequenceEqual(local);

    private static async ValueTask<byte[]> HashAsync(string path, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!File.Exists(path)) return [];
        await using var file = new FileStream(path, FileMode.Open, FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete, 1, FileOptions.Asynchronous | FileOptions.SequentialScan);
        if (file.Length <= 4096)
            return await SHA256.HashDataAsync(file, token).ConfigureAwait(false);

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = ArrayPool<byte>.Shared.Rent(64 * 1024);
        try
        {
            int read;
            while ((read = await file.ReadAsync(buffer, token).ConfigureAwait(false)) != 0)
                hash.AppendData(buffer.AsSpan(0, read));
            return hash.GetHashAndReset();
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer, clearArray: true);
        }
    }
}
