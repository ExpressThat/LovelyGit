using System.Buffers.Binary;
using System.Text;
using CliWrap;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Refs;

namespace ExpressThat.LovelyGit.Services.Git.WorkingTree;

internal enum IndexSelectionAction
{
    Stage,
    Unstage,
    Stash,
}

// Even a literal Git pathspec matches descendants. Check the sources used by
// add (worktree and index), reset (index and HEAD) or stash (all three).
internal static class IndexFileSelection
{
    public static async Task ValidateAsync(
        GitCliService git, ResolveSavedCheckout resolve, GitRepositoryPaths paths,
        IReadOnlyList<string> files, IndexSelectionAction action, CancellationToken token)
    {
        var format = await GitRepositoryDiscovery.ReadObjectFormatAsync(paths.GitDirectory, token)
            .ConfigureAwait(false);
        var index = Path.Combine(paths.WorktreeGitDirectory, "index");
        var before = ReadIndexStamp(index, format);
        var gitlinks = await CheckIndexAsync(git, paths, files, format, action == IndexSelectionAction.Stage, token)
            .ConfigureAwait(false);
        if (action != IndexSelectionAction.Stage)
        {
            var head = await GitHeadReader.ResolveAsync(paths.WorktreeGitDirectory, paths.GitDirectory, format, token)
                .ConfigureAwait(false);
            if (head.HasValue)
                await CheckHeadAsync(head.Value, paths, files, format, token).ConfigureAwait(false);
            await resolve.RecheckAsync(paths, token).ConfigureAwait(false);
            var current = await GitHeadReader.ResolveAsync(paths.WorktreeGitDirectory, paths.GitDirectory, format, token)
                .ConfigureAwait(false);
            if (head != current)
                throw new InvalidOperationException("HEAD changed. Refresh and select the files again.");
        }
        else
        {
            await resolve.RecheckAsync(paths, token).ConfigureAwait(false);
        }

        if (action != IndexSelectionAction.Unstage)
        {
            foreach (var file in files)
            {
                token.ThrowIfCancellationRequested();
                var fullPath = Path.Combine(paths.WorkTreeDirectory, file);
                if (!Directory.Exists(fullPath)) continue;
                // An initialized, tracked submodule is a single gitlink in the index.
                var admin = Path.Combine(fullPath, ".git");
                if (gitlinks?.Contains(file) != true || (!File.Exists(admin) && !Directory.Exists(admin)))
                    throw Changed(file);
            }
        }
        if (ReadIndexStamp(index, format) != before)
            throw new InvalidOperationException("The index changed. Refresh and select the files again.");
    }

    private static (long Length, long Modified, GitObjectId Checksum) ReadIndexStamp(
        string path, GitObjectFormat format)
    {
        var info = new FileInfo(path);
        if (!info.Exists) return default;
        var length = GitObjectId.GetByteLength(format);
        if (info.Length < length) throw new InvalidDataException("The Git index is incomplete.");
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1);
        file.Seek(-length, SeekOrigin.End);
        Span<byte> checksum = stackalloc byte[length];
        file.ReadExactly(checksum);
        return (info.Length, info.LastWriteTimeUtc.Ticks, GitObjectId.FromBytes(checksum, format));
    }

    private static async Task<HashSet<string>?> CheckIndexAsync(
        GitCliService git, GitRepositoryPaths paths, IReadOnlyList<string> files, GitObjectFormat format, bool allowGitlinks,
        CancellationToken token)
    {
        var prefixes = new byte[files.Count][];
        HashSet<string>? gitlinks = null;
        for (var i = 0; i < files.Count; i++)
        {
            token.ThrowIfCancellationRequested();
            var file = files[i];
            var prefix = new byte[Encoding.UTF8.GetByteCount(file) + 1];
            Encoding.UTF8.GetBytes(file, prefix);
            prefix[^1] = (byte)'/';
            prefixes[i] = prefix;
        }

        // Index entries are sorted by UTF-8 bytes. Advance the prefix cursor
        // once per selection, regardless of the number of entries in the index.
        Array.Sort(prefixes, static (left, right) => left.AsSpan().SequenceCompareTo(right));
        var cursor = 0;
        if (GitIndexReader.ScanPaths(paths.WorktreeGitDirectory, format, Visit, token, checkExtensions: true))
        {
            cursor = 0;
            await git.CreateCommand(["ls-files", "--stage", "-z"], paths.WorkTreeDirectory)
                .WithStandardOutputPipe(PipeTarget.Create((stream, ct) =>
                    ReadGitIndexAsync(stream, CheckName, ct)))
                .ExecuteAsync(token).ConfigureAwait(false);
        }
        return gitlinks;

        bool Visit(ReadOnlySpan<byte> name, ReadOnlySpan<byte> entry, ushort flags, ushort extendedFlags)
        {
            const uint gitlink = 0xe000;
            if (cursor < prefixes.Length)
                CheckName(name, BinaryPrimitives.ReadUInt32BigEndian(entry[24..]) == gitlink);
            return true;
        }

        void CheckName(ReadOnlySpan<byte> name, bool isGitlink)
        {
            if (allowGitlinks && isGitlink)
                (gitlinks ??= new(StringComparer.Ordinal)).Add(Encoding.UTF8.GetString(name));
            while (cursor < prefixes.Length)
            {
                var prefix = prefixes[cursor];
                if (name.StartsWith(prefix)) throw Changed(Encoding.UTF8.GetString(prefix.AsSpan(0, prefix.Length - 1)));
                if (name.SequenceCompareTo(prefix) < 0) return;
                cursor++;
            }
        }
    }

    private delegate void CheckIndexName(ReadOnlySpan<byte> name, bool isGitlink);

    // Consume Git's expanded index one NUL-delimited record at a time, including
    // names containing tabs, newlines or non-ASCII bytes.
    private static async Task ReadGitIndexAsync(Stream stream, CheckIndexName check, CancellationToken token)
    {
        var buffer = new byte[32 * 1024];
        var used = 0;
        while (true)
        {
            var count = await stream.ReadAsync(buffer.AsMemory(used), token).ConfigureAwait(false);
            if (count == 0) break;
            used += count;
            var offset = 0;
            while (offset < used)
            {
                var length = buffer.AsSpan(offset, used - offset).IndexOf((byte)0);
                if (length < 0) break;
                var record = buffer.AsSpan(offset, length);
                var tab = record.IndexOf((byte)'\t');
                if (tab < 0) throw new InvalidDataException("Git returned an invalid index record.");
                check(record[(tab + 1)..], record.StartsWith("160000 "u8));
                offset += length + 1;
            }
            used -= offset;
            if (used > 0) buffer.AsSpan(offset, used).CopyTo(buffer);
            if (used == buffer.Length) Array.Resize(ref buffer, checked(buffer.Length * 2));
        }
        if (used != 0) throw new InvalidDataException("Git returned an incomplete index record.");
    }

    private static async Task CheckHeadAsync(
        GitObjectId head, GitRepositoryPaths paths, IReadOnlyList<string> files, GitObjectFormat format,
        CancellationToken token)
    {
        using var store = new GitObjectStore(paths.GitDirectory, format);
        var commit = await store.ReadObjectAsync(head, token).ConfigureAwait(false);
        if (commit.Kind != GitObjectKind.Commit)
            throw new InvalidDataException("Cannot verify the current commit for the selected files.");
        var root = GitObjectParsers.ParseCommitTraversalHeader(head, commit.Data).TreeHash
            ?? throw new InvalidDataException("Cannot verify the current tree for the selected files.");
        var selected = new HashSet<string>(files, StringComparer.Ordinal);
        var parents = new HashSet<string>(StringComparer.Ordinal);
        foreach (var file in files)
        {
            for (var end = file.IndexOf('/'); end >= 0; end = file.IndexOf('/', end + 1))
                parents.Add(file[..end]);
        }

        var pending = new Stack<(GitObjectId Id, string Path)>();
        pending.Push((root, ""));
        while (pending.TryPop(out var tree))
        {
            token.ThrowIfCancellationRequested();
            var data = await store.ReadObjectAsync(tree.Id, token).ConfigureAwait(false);
            var children = GitObjectParsers.ParseTreeEntries(tree.Id, format, data, tree.Path, directoriesOnly: true);
            foreach (var child in children)
            {
                if (selected.Contains(child.Path)) throw Changed(child.Path);
                if (parents.Contains(child.Path)) pending.Push((child.ObjectId, child.Path));
            }
        }
    }

    private static InvalidOperationException Changed(string path) =>
        new($"The selected path '{path}' is a directory. Refresh and select the individual files.");
}
