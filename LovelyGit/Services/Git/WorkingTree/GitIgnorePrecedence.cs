using System.Buffers;
using System.Text;
using CliWrap;
using CliWrap.Buffered;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

namespace ExpressThat.LovelyGit.Services.Git.WorkingTree;

internal static class GitIgnorePrecedence
{
    // A new root rule wins over every prior root rule, but a deeper .gitignore
    // wins over the root. info/exclude also loses to the root .gitignore.
    internal static async Task<bool> CheckAsync(GitCliService git, ResolveSavedCheckout resolve,
        GitRepositoryPaths paths, GitIgnoreTarget target, string relative, bool laterNegation,
        CancellationToken token)
    {
        var directory = paths.WorkTreeDirectory;
        var possible = laterNegation;
        if (target == GitIgnoreTarget.Local && !possible)
            possible = await MayNegateAsync(directory, token).ConfigureAwait(false);
        var name = relative.TrimEnd('/');
        var offset = 0;
        while (name.IndexOf('/', offset) is var next && next >= 0)
        {
            directory = Path.Combine(directory, name[offset..next]);
            if (!Directory.Exists(directory)) break;
            if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Cannot ignore a path inside a linked directory.");
            if (!possible) possible = await MayNegateAsync(directory, token).ConfigureAwait(false);
            offset = next + 1;
        }
        if (!possible) return false;

        // Delegate ambiguous rules (including case folding and ** globs) to Git.
        await resolve.RecheckAsync(paths, token).ConfigureAwait(false);
        var result = await git.CreateCommand(
                ["--git-dir", paths.WorktreeGitDirectory, "--work-tree", paths.WorkTreeDirectory,
                    "--no-optional-locks", "check-ignore", "--no-index", "-v", "-z", "--stdin"],
                paths.WorkTreeDirectory, false)
            .WithStandardInputPipe(PipeSource.FromString($"./{relative}\0", Encoding.UTF8))
            .ExecuteBufferedAsync(token).ConfigureAwait(false);
        if (result.ExitCode == 1 && result.StandardOutput.Length == 0 && result.StandardError.Length == 0)
            return false;
        if (result.ExitCode != 0 || result.StandardError.Length != 0)
            throw new IOException("Could not verify ignore exceptions. " + result.StandardError.Trim());

        // With -v -z each record is source, line number, pattern and pathname.
        var fields = result.StandardOutput.Split('\0');
        if (fields.Length != 5 || fields[0].Length == 0 || fields[2].Length == 0)
            throw new InvalidDataException("Git returned an incomplete ignore rule.");
        if (!fields[2].StartsWith('!')) return false;
        var source = fields[0];
        if (source.EndsWith("/.gitignore", StringComparison.Ordinal) ||
            (source == ".gitignore" && target == GitIgnoreTarget.Local))
        {
            throw new InvalidOperationException(
                $"An exception in {source} (line {fields[1]}) takes priority. Review that rule before ignoring this path.");
        }
        return true;
    }

    private static async Task<bool> MayNegateAsync(string directory, CancellationToken token)
    {
        var file = Path.Combine(directory, ".gitignore");
        if (!File.Exists(file) || (File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0) return false;
        await using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read,
            4096, FileOptions.Asynchronous | FileOptions.SequentialScan);
        var buffer = ArrayPool<byte>.Shared.Rent(16 * 1024);
        try
        {
            int count;
            while ((count = await stream.ReadAsync(buffer, token).ConfigureAwait(false)) > 0)
            {
                if (buffer.AsSpan(0, count).Contains((byte)'!')) return true;
            }
            return false;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }
}
