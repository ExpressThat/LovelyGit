using System.Security.Cryptography;
using System.Text;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Refs;

namespace ExpressThat.LovelyGit.Services.Git.Bisect;

internal sealed class NativeGitBisectStateReader
{
    public async Task<GitBisectState> ReadAsync(
        string repositoryPath,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var paths = await GitRepositoryDiscovery
            .ResolveRepositoryPathsAsync(repositoryPath, cancellationToken)
            .ConfigureAwait(false);
        return await ReadAsync(paths, cancellationToken).ConfigureAwait(false);
    }

    internal async Task<GitBisectState> ReadAsync(GitRepositoryPaths paths, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var startPath = Path.Combine(paths.WorktreeGitDirectory, "BISECT_START");
        if (!BisectReviewFiles.IsFile(startPath)) return new GitBisectState();

        var objectFormat = await GitRepositoryDiscovery
            .ReadObjectFormatAsync(paths.GitDirectory, cancellationToken)
            .ConfigureAwait(false);
        // In --no-checkout sessions HEAD stays on the user's branch.
        // A malformed BISECT_HEAD must never fall back to that unrelated commit.
        var candidate = Path.Combine(paths.WorktreeGitDirectory, "BISECT_HEAD");
        var noCheckout = Path.Exists(candidate);
        GitObjectId? currentHash = null;
        string? currentSubject = null;
        var head = default(GitHeadState);
        try
        {
            if (noCheckout)
            {
                if (GitLooseRefReader.TryReadObjectId(candidate, objectFormat, out var id)) currentHash = id;
            }
            else
            {
                head = await GitHeadReader.ReadAsync(
                    paths.WorktreeGitDirectory, paths.GitDirectory, objectFormat, cancellationToken)
                    .ConfigureAwait(false);
                currentHash = head.Target;
            }
            if (currentHash.HasValue)
            {
                currentSubject = await ReadSubjectAsync(paths.GitDirectory, objectFormat, currentHash.Value, cancellationToken)
                    .ConfigureAwait(false);
            }
        }
        catch (Exception error) when (LovelyGitRepository.IsCommitReadFailure(error, cancellationToken))
        {
            // Preserve the active session and its reset action when an object disappears.
        }
        using var review = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var (badCommit, goodCommits) = ReadBisectRefs(
            paths.WorktreeGitDirectory, objectFormat, review, cancellationToken);
        var state = new GitBisectState
        {
            IsActive = true,
            IsNoCheckout = noCheckout,
            RevisionError = currentSubject == null
                ? "The revision under test is missing or unreadable. Restore access and reload, or reset the session."
                : null,
            StartingReference = ReadStartingReference(startPath, review),
            CurrentCommit = currentHash?.ToString(),
            CurrentSubject = currentSubject,
            BadCommit = badCommit,
            GoodCommits = goodCommits,
        };

        BisectReviewFiles.Append(paths.WorktreeGitDirectory, review, state, objectFormat, cancellationToken);
        state.StateId = ReviewId(review, paths, startPath, state, head);
        return state;
    }

    private static string ReviewId(IncrementalHash review, GitRepositoryPaths paths, string start,
        GitBisectState state, GitHeadState head)
    {
        // Skip can change the session even if the same candidate is selected again.
        var identity = new StringBuilder()
            .Append(paths.WorkTreeDirectory).Append('\0').Append(paths.WorktreeGitDirectory).Append('\0')
            .Append(paths.GitDirectory).Append('\0').Append(head.ReviewReference).Append('\0')
            .Append(File.GetLastWriteTimeUtc(start).Ticks).Append(':')
            .Append(state.StartingReference).Append('\0')
            .Append(state.IsNoCheckout).Append(':').Append(state.CurrentCommit).Append(':')
            .Append(state.BadCommit).Append(':').Append(state.FirstBadCommit).Append(':')
            .AppendJoin(',', state.GoodCommits);
        review.AppendData(Encoding.UTF8.GetBytes(identity.ToString()));
        return Convert.ToHexString(review.GetHashAndReset());
    }

    private static async Task<string> ReadSubjectAsync(
        string gitDirectory,
        GitObjectFormat objectFormat,
        GitObjectId commitId,
        CancellationToken cancellationToken)
    {
        using var objectStore = new GitObjectStore(gitDirectory, objectFormat);
        var data = await objectStore.ReadObjectAsync(
                commitId, cacheObject: false, cancellationToken)
            .ConfigureAwait(false);
        if (data.Kind != GitObjectKind.Commit)
        {
            throw new InvalidDataException($"Bisect HEAD is not a commit: {commitId}");
        }
        return GitObjectParsers.ParseCommit(commitId, data.Data).Subject;
    }

    private static (string? Bad, List<string> Good) ReadBisectRefs(
        string worktreeGitDirectory,
        GitObjectFormat objectFormat,
        IncrementalHash review,
        CancellationToken cancellationToken)
    {
        var directory = Path.Combine(worktreeGitDirectory, "refs", "bisect");
        if (!Directory.Exists(directory)) return (null, []);
        string? bad = null;
        var good = new HashSet<string>(StringComparer.Ordinal);
        var files = Directory.GetFiles(directory);
        Array.Sort(files, StringComparer.Ordinal);
        Span<byte> target = stackalloc byte[64];
        foreach (var path in files)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var name = Path.GetFileName(path);
            var valid = GitLooseRefReader.TryReadObjectId(path, objectFormat, out var id);
            // Skip refs and custom term names influence Git even without a new log entry.
            review.AppendData(System.Runtime.InteropServices.MemoryMarshal.AsBytes(name.AsSpan()));
            review.AppendData(valid ? "\0\u0001"u8 : "\0\0"u8);
            if (!valid) continue;
            var length = Encoding.ASCII.GetBytes(id.Value, target);
            review.AppendData(target[..length]);
            if (name == "bad") bad = id.Value;
            else if (name.StartsWith("good-", StringComparison.Ordinal)) good.Add(id.Value);
        }
        return (bad, good.Order(StringComparer.Ordinal).ToList());
    }

    private static string? ReadStartingReference(string path, IncrementalHash review)
    {
        using var handle = File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var length = RandomAccess.GetLength(handle);
        if (length > 4096) throw new InvalidDataException("BISECT_START exceeds the maximum reference length.");
        Span<byte> bytes = stackalloc byte[(int)length];
        var offset = 0;
        while (offset < bytes.Length)
        {
            var count = RandomAccess.Read(handle, bytes[offset..], offset);
            if (count == 0) throw new EndOfStreamException("BISECT_START changed. Reload the session.");
            offset += count;
        }
        review.AppendData(bytes);
        review.AppendData("\0"u8);
        var value = Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF').Trim();
        return value.Length == 0 ? null : value;
    }
}
