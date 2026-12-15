using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

namespace ExpressThat.LovelyGit.Services.Git.WorkingTree;

// Both the built-in editor and git mergetool publish one reviewed path.
// Never restore an index snapshot over changes staged by another process.
internal sealed class ConflictResultWriter(
    ResolveSavedCheckout resolve,
    GitRepositoryPaths paths,
    string path,
    GitObjectFormat format,
    string expectedFingerprint,
    WorkingTreeIndexService index)
{
    public async Task VerifyAsync(IReadOnlyDictionary<int, GitIndexEntry> entries, CancellationToken token)
    {
        var target = ResolveFile(paths.WorkTreeDirectory, path);
        if (entries.Values.Any(item => item.Mode is "120000" or "160000"))
            throw new InvalidOperationException("Resolve link and submodule conflicts in Git.");
        var actual = await ConflictResolutionService.ConflictFingerprintAsync(target, entries, token).ConfigureAwait(false);
        if (actual != expectedFingerprint)
            throw new InvalidOperationException("The result changed after the resolver opened. Reload it before resolving.");
    }

    public async Task ApplyAsync(Func<string, CancellationToken, Task>? write, CancellationToken token)
    {
        await resolve.RecheckAsync(paths, token).ConfigureAwait(false);
        var target = ResolveFile(paths.WorkTreeDirectory, path);
        var temporary = target + $".lovelygit-result-{Guid.NewGuid():N}";
        var backup = target + $".lovelygit-backup-{Guid.NewGuid():N}";
        try
        {
            if (write != null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                await write(temporary, token).ConfigureAwait(false);
            }
            var candidate = await ConflictResolutionService.FingerprintAsync(temporary, token).ConfigureAwait(false);
            await resolve.RecheckAsync(paths, token).ConfigureAwait(false);
            var entries = await ConflictResolutionService.ReadConflictEntriesAsync(
                paths.WorktreeGitDirectory, format, path, token).ConfigureAwait(false);
            await VerifyAsync(entries, token).ConfigureAwait(false);
            await InstallAsync(target, write == null ? null : temporary, backup, candidate, token).ConfigureAwait(false);
        }
        finally
        {
            if (File.Exists(temporary))
            {
                await resolve.RecheckAsync(paths, CancellationToken.None).ConfigureAwait(false);
                ResolveFile(paths.WorkTreeDirectory, path);
                File.Delete(temporary);
            }
        }
    }

    private async Task InstallAsync(
        string target, string? temporary, string backup, string candidate, CancellationToken token)
    {
        ResolveFile(paths.WorkTreeDirectory, path);
        var original = File.Exists(target);
        // A failed backup must leave the original in place.
        if (original) File.Move(target, backup);
        var installed = false;
        try
        {
            if (temporary != null)
            {
                File.Move(temporary, target);
                installed = true;
            }
            await resolve.RecheckAsync(paths, token).ConfigureAwait(false);
            await RequireOriginalAsync(backup, token).ConfigureAwait(false);
            await RequireCandidateAsync(target, candidate, token).ConfigureAwait(false);
            await index.StageVerifiedAsync(paths, [path], token).ConfigureAwait(false);
        }
        catch
        {
            await resolve.RecheckAsync(paths, CancellationToken.None).ConfigureAwait(false);
            await RequireOriginalAsync(backup, CancellationToken.None).ConfigureAwait(false);
            if (installed || temporary == null)
                await RequireCandidateAsync(target, candidate, CancellationToken.None).ConfigureAwait(false);
            if (original) File.Move(backup, target, overwrite: installed);
            else if (installed) File.Delete(target);
            throw;
        }

        await resolve.RecheckAfterGitAsync(paths).ConfigureAwait(false);
        ResolveFile(paths.WorkTreeDirectory, path);
        if (original) File.Delete(backup);
    }

    // Git may have committed its index lock even if the caller saw cancellation.
    // Only roll back while the original conflict is still in the live index.
    private async Task RequireOriginalAsync(string backup, CancellationToken token)
    {
        ResolveFile(paths.WorkTreeDirectory, path);
        RejectLink(backup);
        var entries = await new GitIndexReader()
            .ReadEntriesForPathAsync(paths.WorktreeGitDirectory, format, path, token).ConfigureAwait(false);
        var stages = entries.Where(entry => entry.Stage is >= 1 and <= 3).ToDictionary(entry => entry.Stage);
        if (stages.Count == 0 ||
            await ConflictResolutionService.ConflictFingerprintAsync(backup, stages, token)
                .ConfigureAwait(false) != expectedFingerprint)
            throw new InvalidOperationException(
                "The original file or its conflict stages changed. Review the index and any .lovelygit-backup file before retrying.");
    }

    private async Task RequireCandidateAsync(string file, string candidate, CancellationToken token)
    {
        ResolveFile(paths.WorkTreeDirectory, path);
        var actual = await ConflictResolutionService.FingerprintAsync(file, token).ConfigureAwait(false);
        if (candidate != actual)
            throw new InvalidOperationException(
                "The file changed during resolution. Review the latest edits and any .lovelygit-backup file before retrying.");
    }

    internal static string ResolveFile(string root, string path)
    {
        var result = WorkingTreePath.Resolve(root, path);
        for (var end = path.IndexOf('/'); end >= 0; end = path.IndexOf('/', end + 1))
            RejectLink(Path.Combine(root, path[..end]));
        RejectLink(result);
        if (Directory.Exists(result))
            throw new InvalidOperationException("A conflict result must be a file.");
        return result;
    }

    private static void RejectLink(string file)
    {
        try
        {
            if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidOperationException("Symbolic-link conflicts are not supported yet.");
        }
        catch (IOException error) when (error is FileNotFoundException or DirectoryNotFoundException)
        {
            // A deleted side can legitimately have no working file.
        }
    }
}
