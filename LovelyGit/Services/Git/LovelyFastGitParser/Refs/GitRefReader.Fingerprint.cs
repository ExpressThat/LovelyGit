using System.Runtime.InteropServices;
using System.Security.Cryptography;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Worktrees;

namespace ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Refs;

internal static partial class GitRefReader
{
    // HEAD belongs to the checkout. The shared ref cache is valid across
    // worktrees, but a search also depends on the selected checkout's HEAD.
    internal readonly record struct RefContents(string Loose, string? Packed, string? Stash);
    internal readonly record struct RefFingerprint(RefContents Contents, string Head);

    internal static async Task<RefFingerprint> CreateFingerprintAsync(
        string gitDirectory,
        string? worktreeGitDirectory = null,
        int maxTags = DefaultTagLimit,
        GitObjectFormat objectFormat = GitObjectFormat.Sha1,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var loose = await GitLooseRefFileEnumerator.ReadSummaryRefsAsync(
            gitDirectory, objectFormat, maxTags, cancellationToken).ConfigureAwait(false);
        var contents = new RefContents(
            HashLooseRefs(loose, cancellationToken),
            await HashFileAsync(Path.Combine(gitDirectory, "packed-refs"), cancellationToken).ConfigureAwait(false),
            await HashFileAsync(StashPath(gitDirectory), cancellationToken).ConfigureAwait(false));
        return new RefFingerprint(contents,
            GitWorktreeMetadata.ReadHead(worktreeGitDirectory ?? gitDirectory, current: true, cancellationToken));
    }

    private static string StashPath(string gitDirectory) => Path.Combine(gitDirectory, "logs", "refs", "stash");

    private static async Task<bool> FilesMatchAsync(string gitDirectory, RefContents contents, CancellationToken token) =>
        contents.Packed == await HashFileAsync(Path.Combine(gitDirectory, "packed-refs"), token).ConfigureAwait(false) &&
        contents.Stash == await HashFileAsync(StashPath(gitDirectory), token).ConfigureAwait(false);

    private static async Task<string?> HashFileAsync(string path, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!File.Exists(path)) return null;
        await using var input = new FileStream(path, FileMode.Open, FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete, 1, FileOptions.Asynchronous | FileOptions.SequentialScan);
        return Convert.ToHexString(await SHA256.HashDataAsync(input, token).ConfigureAwait(false));
    }

    private static string HashLooseRefs(IReadOnlyList<GitLooseRefFile> refs, CancellationToken token)
    {
        if (refs.Count == 0) return string.Empty;
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        for (var i = 0; i < refs.Count; i++)
        {
            token.ThrowIfCancellationRequested();
            var entry = refs[i];
            // NUL cannot occur in a filesystem name. The target width is fixed
            // by the repository object format, which is part of the cache key.
            hash.AppendData(MemoryMarshal.AsBytes(entry.FullName.AsSpan()));
            hash.AppendData([0, 0]);
            hash.AppendData(MemoryMarshal.AsBytes(entry.Target.Value.AsSpan()));
        }
        return Convert.ToHexString(hash.GetHashAndReset());
    }
}
