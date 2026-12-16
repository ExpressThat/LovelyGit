using System.Buffers;
using System.Security.Cryptography;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

namespace ExpressThat.LovelyGit.Services.Git.WorkingTree;

internal sealed class GitIgnoreFile(GitRepositoryPaths paths, GitIgnoreTarget target, GitCliService git)
{
    internal string Destination { get; } = target == GitIgnoreTarget.Shared
        ? Path.Combine(paths.WorkTreeDirectory, ".gitignore")
        : Path.Combine(paths.GitDirectory, "info", "exclude");

    internal async Task<bool> AddAsync(ResolveSavedCheckout resolve, string relativePath, string pattern,
        CancellationToken token)
    {
        var before = Inspect();
        var scan = new GitIgnoreRuleScan(pattern);
        if (before != null)
        {
            await using var input = OpenOriginal();
            await scan.ReadAsync(input, token).ConfigureAwait(false);
        }

        var overridden = await GitIgnorePrecedence.CheckAsync(
            git, resolve, paths, target, relativePath, scan.LaterNegation, token).ConfigureAwait(false);
        if (scan.Listed && !overridden)
        {
            RequireUnchanged(before);
            return false;
        }

        await resolve.RecheckAsync(paths, token).ConfigureAwait(false);
        RequireUnchanged(before);
        if (target == GitIgnoreTarget.Local)
        {
            // Only the info directory may be missing. Never recreate the Git directory.
            if (!Directory.Exists(paths.GitDirectory)) throw Changed();
            Directory.CreateDirectory(Path.GetDirectoryName(Destination)!);
            RequireUnchanged(before);
        }

        var temporary = Destination + ".lock";
        var suffix = scan.Suffix();
        var expected = scan.ExpectedHash ?? SHA256.HashData(suffix);
        DirectoryIdentity? owned = null;
        try
        {
            await using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write,
                             FileShare.Read, 4096, FileOptions.Asynchronous))
            {
                owned = Identify(temporary);
                if (before != null)
                {
                    if (!OperatingSystem.IsWindows())
                        File.SetUnixFileMode(temporary, File.GetUnixFileMode(Destination));
                    await using var input = OpenOriginal();
                    await input.CopyToAsync(output, token).ConfigureAwait(false);
                }
                await output.WriteAsync(suffix, token).ConfigureAwait(false);
            }

            await resolve.RecheckAsync(paths, token).ConfigureAwait(false);
            RequireUnchanged(before);
            // A save in place can preserve both file identity and timestamps.
            // Hold off writers during the final comparison and allow atomic replacement.
            if (Identify(temporary) != owned) throw Changed();
            await using var candidate = OpenForVerification(temporary);
            if (!await MatchesAsync(candidate, expected, token).ConfigureAwait(false))
            {
                // Another writer took over our lock. Leave their file alone.
                owned = null;
                throw Changed();
            }
            await using var current = before == null ? null : OpenForVerification(Destination);
            if (current != null && !await MatchesAsync(current, scan.OriginalHash, token).ConfigureAwait(false))
                throw Changed();
            await resolve.RecheckAsync(paths, token).ConfigureAwait(false);
            RequireUnchanged(before);
            if (Identify(temporary) != owned) throw Changed();
            token.ThrowIfCancellationRequested();
            if (before == null) File.Move(temporary, Destination);
            else
            {
                // ReplaceFile on Windows needs write access to merge file metadata.
                candidate.Dispose();
                File.Replace(temporary, Destination, null);
            }
            owned = null;
            return true;
        }
        finally
        {
            if (owned != null)
            {
                await resolve.RecheckAsync(paths, CancellationToken.None).ConfigureAwait(false);
                CheckParent();
                if (File.Exists(temporary) && Identify(temporary) == owned) File.Delete(temporary);
            }
        }
    }

    private static FileStream OpenForVerification(string file) =>
        new(file, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete,
            4096, FileOptions.Asynchronous | FileOptions.SequentialScan);

    private static async Task<bool> MatchesAsync(FileStream stream, byte[] expected, CancellationToken token)
    {
        using var digest = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = ArrayPool<byte>.Shared.Rent(64 * 1024);
        try
        {
            int count;
            while ((count = await stream.ReadAsync(buffer, token).ConfigureAwait(false)) > 0)
                digest.AppendData(buffer, 0, count);
            return digest.GetHashAndReset().AsSpan().SequenceEqual(expected);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    private FileStream OpenOriginal() =>
        new(Destination, FileMode.Open, FileAccess.Read, FileShare.Read,
            4096, FileOptions.Asynchronous | FileOptions.SequentialScan);

    private void RequireUnchanged(Snapshot? before)
    {
        if (Inspect() != before) throw Changed();
    }

    private Snapshot? Inspect()
    {
        CheckParent();
        var attributes = Attributes(Destination);
        if (attributes == null) return null;
        if ((attributes & (FileAttributes.Directory | FileAttributes.ReadOnly)) != 0)
            throw new IOException("The ignore file must be a writable file.");
        var info = new FileInfo(Destination);
        return new Snapshot(Identify(Destination), info.Length, info.LastWriteTimeUtc);
    }

    private void CheckParent()
    {
        if (target == GitIgnoreTarget.Local) _ = Attributes(Path.GetDirectoryName(Destination)!);
    }

    private static FileAttributes? Attributes(string path)
    {
        try
        {
            var attributes = File.GetAttributes(path);
            if ((attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Cannot edit an ignore file through a link.");
            return attributes;
        }
        catch (FileNotFoundException) { return null; }
        catch (DirectoryNotFoundException) { return null; }
    }

    private static DirectoryIdentity Identify(string file)
    {
        if (Attributes(file) == null) throw Changed();
        return DirectoryIdentity.Read(file) ?? throw Changed();
    }

    private static IOException Changed() =>
        new("The ignore file changed or could not be verified. Refresh before trying again.");

    private sealed record Snapshot(DirectoryIdentity Identity, long Length, DateTime Modified);
}
