using System.Buffers;
using System.Security.Cryptography;
using System.Text;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

namespace ExpressThat.LovelyGit.Services.Git.WorkingTree;

internal static class WorkingTreeDiscardReview
{
    // Only the digest crosses the bridge. Never retain the user's file contents between requests.
    public static async Task<(string Full, string Untracked)> CaptureAsync(
        GitRepositoryPaths paths,
        IReadOnlyList<string> tracked,
        IReadOnlyList<string> untracked,
        CancellationToken cancellationToken,
        bool afterRestore = false)
    {
        using var review = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        using var content = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = ArrayPool<byte>.Shared.Rent(64 * 1024);
        try
        {
            Append(paths.WorkTreeDirectory);
            Append(paths.WorktreeGitDirectory);
            Append(paths.GitDirectory);
            if (!Directory.Exists(Path.Combine(paths.GitDirectory, "objects")))
            {
                throw new InvalidOperationException("The Git object directory is unavailable. Reopen the repository.");
            }
            if (OperatingSystem.IsWindows())
            {
                Append(Directory.GetCreationTimeUtc(paths.WorktreeGitDirectory).Ticks.ToString("X"));
            }
            await ReadAsync(Path.Combine(paths.WorktreeGitDirectory, "HEAD"), optional: false).ConfigureAwait(false);
            foreach (var path in untracked)
            {
                await AddFileAsync(path, trackedFile: false).ConfigureAwait(false);
            }
            // Restore can refresh index timestamps. Only the untracked group and
            // checkout identity should still match immediately before clean.
            var remaining = Convert.ToHexString(review.GetCurrentHash());
            if (afterRestore) return (string.Empty, remaining);
            await ReadAsync(Path.Combine(paths.WorktreeGitDirectory, "index"), optional: true).ConfigureAwait(false);
            foreach (var path in tracked)
            {
                await AddFileAsync(path, trackedFile: true).ConfigureAwait(false);
            }
            return (Convert.ToHexString(review.GetHashAndReset()), remaining);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer, clearArray: true);
        }

        void Append(string text)
        {
            // Length-prefix variable fields so unusual filenames cannot move a boundary.
            var length = Encoding.UTF8.GetBytes(text, buffer);
            Span<byte> size = stackalloc byte[4];
            System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(size, length);
            review.AppendData(size);
            review.AppendData(buffer.AsSpan(0, length));
        }

        async Task AddFileAsync(string path, bool trackedFile)
        {
            cancellationToken.ThrowIfCancellationRequested();
            review.AppendData(trackedFile ? "T"u8 : "U"u8);
            Append(path);
            var fullPath = Path.Combine(paths.WorkTreeDirectory, path);
            // A stale path must never make the preview read through a new link.
            for (var separator = path.IndexOf('/'); separator >= 0; separator = path.IndexOf('/', separator + 1))
            {
                RejectLink(Path.Combine(paths.WorkTreeDirectory, path[..separator]));
            }
            RejectLink(fullPath);
            await ReadAsync(fullPath, optional: trackedFile).ConfigureAwait(false);
        }

        async Task ReadAsync(string file, bool optional)
        {
            try
            {
                await using var stream = new FileStream(file, FileMode.Open, FileAccess.Read,
                    FileShare.Read, bufferSize: 1, FileOptions.Asynchronous | FileOptions.SequentialScan);
                int length;
                while ((length = await stream.ReadAsync(buffer.AsMemory(), cancellationToken).ConfigureAwait(false)) > 0)
                {
                    content.AppendData(buffer.AsSpan(0, length));
                }
                review.AppendData("P"u8);
                var count = content.GetHashAndReset(buffer);
                review.AppendData(buffer.AsSpan(0, count));
            }
            catch (IOException error) when (optional && error is FileNotFoundException or DirectoryNotFoundException)
            {
                review.AppendData("M"u8);
            }
        }
    }

    private static void RejectLink(string path)
    {
        try
        {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            {
                throw new InvalidOperationException("Discarding files through symbolic links is not supported.");
            }
        }
        catch (IOException error) when (error is FileNotFoundException or DirectoryNotFoundException)
        {
            // Deleted tracked files can be restored. A missing required file fails when opened.
        }
    }
}
