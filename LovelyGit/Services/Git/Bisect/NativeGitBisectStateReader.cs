using System.Runtime.InteropServices;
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
        var startPath = Path.Combine(paths.WorktreeGitDirectory, "BISECT_START");
        if (!File.Exists(startPath)) return new GitBisectState();

        var objectFormat = await GitRepositoryDiscovery
            .ReadObjectFormatAsync(paths.GitDirectory, cancellationToken)
            .ConfigureAwait(false);
        // In --no-checkout sessions HEAD stays on the user's branch.
        // A malformed BISECT_HEAD must never fall back to that unrelated commit.
        var candidate = Path.Combine(paths.WorktreeGitDirectory, "BISECT_HEAD");
        var noCheckout = Path.Exists(candidate);
        GitObjectId? currentHash = null;
        string? currentSubject = null;
        try
        {
            currentHash = noCheckout
                ? GitLooseRefReader.TryReadObjectId(candidate, objectFormat, out var id) ? id : null
                : await GitHeadReader.ResolveAsync(
                    paths.WorktreeGitDirectory, paths.GitDirectory, objectFormat, cancellationToken)
                    .ConfigureAwait(false);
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
        var logPath = Path.Combine(paths.WorktreeGitDirectory, "BISECT_LOG");
        var (badCommit, goodCommits) = ReadBisectRefs(
            paths.WorktreeGitDirectory, objectFormat, cancellationToken);
        var state = new GitBisectState
        {
            IsActive = true,
            IsNoCheckout = noCheckout,
            RevisionError = currentSubject == null
                ? "The revision under test is missing or unreadable. Restore access and reload, or reset the session."
                : null,
            StartingReference = await ReadTrimmedAsync(startPath, cancellationToken).ConfigureAwait(false),
            CurrentCommit = currentHash?.ToString(),
            CurrentSubject = currentSubject,
            BadCommit = badCommit,
            GoodCommits = goodCommits,
        };

        using var review = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        if (File.Exists(logPath))
        {
            await PooledTextLineReader.ReadAsync(logPath, (review, state, objectFormat),
                static (line, context) =>
                {
                    context.review.AppendData(MemoryMarshal.AsBytes(line));
                    context.review.AppendData("\n"u8);
                    ReadFirstBadCommit(line, context.objectFormat, context.state);
                }, cancellationToken, bufferSize: 4096).ConfigureAwait(false);
        }
        state.StateId = ReviewId(review, paths, startPath, state);
        return state;
    }

    private static string ReviewId(IncrementalHash review, GitRepositoryPaths paths, string start, GitBisectState state)
    {
        // Skip can change the session even if the same candidate is selected again.
        var identity = new StringBuilder()
            .Append(paths.WorkTreeDirectory).Append('\0').Append(paths.WorktreeGitDirectory).Append('\0')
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
        CancellationToken cancellationToken)
    {
        var directory = Path.Combine(worktreeGitDirectory, "refs", "bisect");
        if (!Directory.Exists(directory)) return (null, []);
        string? bad = null;
        var good = new HashSet<string>(StringComparer.Ordinal);
        foreach (var path in Directory.EnumerateFiles(directory, "*", SearchOption.TopDirectoryOnly))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var name = Path.GetFileName(path);
            if (name != "bad" && !name.StartsWith("good-", StringComparison.Ordinal)) continue;
            if (!GitLooseRefReader.TryReadObjectId(path, objectFormat, out var id)) continue;
            if (name == "bad") bad = id.ToString();
            else good.Add(id.ToString());
        }
        return (bad, good.Order(StringComparer.Ordinal).ToList());
    }

    private static async Task<string?> ReadTrimmedAsync(
        string path,
        CancellationToken cancellationToken)
    {
        var value = (await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false)).Trim();
        return value.Length == 0 ? null : value;
    }

    private static void ReadFirstBadCommit(
        ReadOnlySpan<char> line,
        GitObjectFormat format,
        GitBisectState state)
    {
        const string legacy = "# first bad commit: [";
        const string quoted = "# first 'bad' commit: [";
        var start = line.StartsWith(quoted, StringComparison.Ordinal) ? quoted.Length
            : line.StartsWith(legacy, StringComparison.Ordinal) ? legacy.Length
            : 0;
        if (start == 0) return;
        var remainder = line[start..];
        var end = remainder.IndexOf(']');
        if (end > 0 && GitObjectId.TryParse(remainder[..end], format, out var id))
        {
            state.FirstBadCommit = id.ToString();
        }
    }
}
