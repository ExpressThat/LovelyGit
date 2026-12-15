using System.Text;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

namespace ExpressThat.LovelyGit.Services.Git.WorkingTree;

internal sealed partial class WorkingTreeIndexService
{
    private static readonly UTF8Encoding PatchEncoding = new(false, true);

    private static async Task<byte[]> PreparePatchAsync(
        GitRepositoryPaths paths,
        string path,
        PartialStageSelection selected,
        bool reverse,
        bool untracked,
        CancellationToken token)
    {
        var format = await GitRepositoryDiscovery.ReadObjectFormatAsync(paths.GitDirectory, token)
            .ConfigureAwait(false);
        var entries = await new GitIndexReader().ReadEntriesForPathAsync(
            paths.WorktreeGitDirectory, format, path, token).ConfigureAwait(false);
        if (untracked && entries.Count != 0)
            throw new InvalidOperationException("This file is no longer untracked. Refresh before staging.");
        if (entries.Count > 1 || entries is [{ Stage: not 0 }] || (!untracked && !reverse && entries.Count == 0))
            throw PartialStageSelection.Stale();

        var entry = entries.FirstOrDefault();
        using var store = new GitObjectStore(paths.GitDirectory, format);
        var indexed = entry == null ? "" : await ReadTextAsync(entry.ObjectId, entry.Mode).ConfigureAwait(false);
        string other;
        string? createMode = null;
        var absent = false;
        if (reverse)
        {
            var head = await WorkingTreeChangeService.ReadHeadFileAsync(paths, format, store, path, token)
                .ConfigureAwait(false);
            if (head == null && entry == null) throw PartialStageSelection.Stale();
            absent = head == null;
            other = head == null ? "" : await ReadTextAsync(head.ObjectId, head.Mode).ConfigureAwait(false);
            if (entry == null) createMode = head!.Mode;
        }
        else
        {
            var file = WorkingTreePath.Resolve(paths.WorkTreeDirectory, path);
            try
            {
                if ((File.GetAttributes(file) & (FileAttributes.ReparsePoint | FileAttributes.Directory)) != 0)
                    throw new InvalidOperationException("Only regular files support partial staging.");
                if (untracked)
                {
                    createMode = !OperatingSystem.IsWindows() && (File.GetUnixFileMode(file) & UnixFileMode.UserExecute) != 0
                        ? "100755"
                        : "100644";
                }
                var bytes = await WorkingTreeChangeService.ReadWorkingFileAsync(file, true, token)
                    .ConfigureAwait(false);
                other = Decode(bytes);
            }
            catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException)
            {
                if (untracked) throw PartialStageSelection.Stale();
                absent = true;
                other = "";
            }
        }

        token.ThrowIfCancellationRequested();
        var result = reverse
            ? selected.Apply(other, indexed, true, token)
            : selected.Apply(indexed, other, false, token);
        if (result == indexed) throw PartialStageSelection.Stale();
        var deleteMode = absent && result.Length == 0 ? entry?.Mode : null;
        return PartialStagePatch.Build(path, indexed, result, createMode, deleteMode);

        async Task<string> ReadTextAsync(GitObjectId id, string mode)
        {
            if (mode is not ("100644" or "100755"))
                throw new InvalidOperationException("Only regular files support partial staging.");
            var bytes = await WorkingTreeChangeService.ReadDiffBlobAsync(store, id, mode, token).ConfigureAwait(false);
            return Decode(bytes);
        }
    }

    private static string Decode(byte[]? bytes)
    {
        if (bytes == null || bytes.AsSpan().Contains((byte)0))
            throw new InvalidOperationException("Binary files must be staged as whole files.");
        try
        {
            return PatchEncoding.GetString(bytes);
        }
        catch (DecoderFallbackException error)
        {
            throw new InvalidOperationException("Stage files with non-UTF-8 content as whole files.", error);
        }
    }

    private static string? FirstNonEmptyLine(string text)
    {
        foreach (var line in text.AsSpan().EnumerateLines())
        {
            var trimmed = line.Trim();
            if (!trimmed.IsEmpty)
            {
                return trimmed.ToString();
            }
        }

        return null;
    }
}
