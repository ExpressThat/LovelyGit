using System.Buffers;
using System.Text;
using CliWrap;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;

namespace ExpressThat.LovelyGit.Services.Git.SparseCheckout;

// In cone mode Git may remove an entire excluded tracked directory when its
// only remaining files are ignored. An unrelated untracked folder is safe.
internal sealed class SparseIgnoredFiles
{
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    private readonly Folder _root = new(string.Empty);
    private int _outside;

    private sealed class Folder(string example)
    {
        public readonly string Example = example;
        public Dictionary<string, Folder>? Children;
        public bool Parent;
        public bool Selected;
        public bool MixedCase;

        public Folder? Find(ReadOnlySpan<char> part)
        {
            if (Children != null && Children.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(part, out var child))
                return child;
            return null;
        }
    }

    internal static async Task CheckAsync(GitCliService git, GitRepositoryPaths paths, string normalized,
        CancellationToken token)
    {
        SparseIgnoredFiles? candidates = null;
        await ListAsync(git, paths, ignored: true, path =>
        {
            if (!path.Contains('/')) return;
            candidates ??= new SparseIgnoredFiles();
            candidates.AddIgnored(path);
        }, token).ConfigureAwait(false);
        if (candidates == null) return;
        candidates.ApplySelection(normalized, token);
        if (candidates._outside == 0) return;

        var format = await GitRepositoryDiscovery.ReadObjectFormatAsync(paths.GitDirectory, token)
            .ConfigureAwait(false);
        var fallback = GitIndexReader.ScanPaths(paths.WorktreeGitDirectory, format,
            (name, _, _, _) =>
            {
                candidates.CheckIndexEntry(name);
                return true;
            }, token, checkExtensions: true);
        // Split and sparse indexes can omit paths from the on-disk index.
        if (fallback)
            await ListAsync(git, paths, ignored: false, candidates.CheckTracked, token).ConfigureAwait(false);
    }

    // Index the ignored directories, not all the paths in the user's draft.
    // One example per excluded directory is enough to explain a refusal.
    internal void AddIgnored(ReadOnlySpan<char> path)
    {
        var current = _root;
        string? example = null;
        foreach (var range in path.Split('/'))
        {
            if (range.End.Value == path.Length) break;
            var part = path[range];
            var next = current.Find(part);
            if (next == null)
            {
                next = new Folder(example ??= path.ToString());
                // Disk casing can differ from the tracked name. Detect potential
                // collisions conservatively, but require exact selections below.
                current.Children ??= new(StringComparer.OrdinalIgnoreCase);
                current.Children.Add(part.ToString(), next);
                _outside++;
            }
            else if (!next.Example.AsSpan()[range].SequenceEqual(part))
            {
                next.MixedCase = true;
            }
            current = next;
        }
    }

    internal void ApplySelection(string normalized, CancellationToken token)
    {
        foreach (var line in normalized.AsSpan().Split('\n'))
        {
            token.ThrowIfCancellationRequested();
            var path = normalized.AsSpan()[line];
            var current = _root;
            foreach (var range in path.Split('/'))
            {
                var child = current.Find(path[range]);
                if (child == null || child.Selected) break;
                if (child.MixedCase || !child.Example.AsSpan()[range].SequenceEqual(path[range])) break;
                // Direct files in the parents of each selected directory stay visible.
                if (!child.Parent) _outside--;
                if (range.End.Value == path.Length) child.Selected = true;
                else child.Parent = true;
                current = child;
            }
            if (_outside == 0) break;
        }
    }

    private void CheckIndexEntry(ReadOnlySpan<byte> name)
    {
        if (!name.Contains((byte)'/')) return;
        char[]? rented = null;
        Span<char> buffer = name.Length <= 512
            ? stackalloc char[512]
            : (rented = ArrayPool<char>.Shared.Rent(name.Length));
        try
        {
            CheckTracked(buffer[..StrictUtf8.GetChars(name, buffer)]);
        }
        finally
        {
            if (rented != null) ArrayPool<char>.Shared.Return(rented);
        }
    }

    internal void CheckTracked(ReadOnlySpan<char> path)
    {
        var current = _root;
        foreach (var range in path.Split('/'))
        {
            if (range.End.Value == path.Length) break;
            var next = current.Find(path[range]);
            if (next == null || next.Selected) return;
            current = next;
            if (!current.Parent)
                throw new InvalidOperationException(
                    $"Sparse checkout could delete ignored files such as '{current.Example}'. " +
                    "Include the directory or move the files outside the repository before trying again.");
        }
    }

    private static async Task ListAsync(GitCliService git, GitRepositoryPaths paths, bool ignored,
        Action<ReadOnlySpan<char>> visit, CancellationToken token)
    {
        string[] args = ignored
            ? ["--others", "--ignored", "--exclude-standard", "--directory", "--no-empty-directory"]
            : ["--cached"];
        var errors = new StringBuilder();
        var result = await git.CreateCommand(
                ["--git-dir", paths.WorktreeGitDirectory, "--work-tree", paths.WorkTreeDirectory,
                    "--no-optional-locks", "-c", "core.fsmonitor=false", "-c", "core.untrackedCache=false",
                    "-c", "advice.sparseIndexExpanded=false",
                    "ls-files", "-z", .. args], paths.WorkTreeDirectory, false)
            .WithStandardOutputPipe(PipeTarget.Create((stream, ct) => ReadPathsAsync(stream, visit, ct)))
            .WithStandardErrorPipe(PipeTarget.ToStringBuilder(errors))
            .ExecuteAsync(token).ConfigureAwait(false);
        if (result.ExitCode != 0 || errors.Length != 0)
            throw new InvalidOperationException(
                "Git could not verify ignored files before sparse checkout. " + errors.ToString().Trim());
    }

    internal static async Task ReadPathsAsync(Stream stream, Action<ReadOnlySpan<char>> visit, CancellationToken token)
    {
        using var reader = new StreamReader(stream, StrictUtf8, detectEncodingFromByteOrderMarks: false, leaveOpen: true);
        var buffer = ArrayPool<char>.Shared.Rent(32 * 1024);
        try
        {
            var carry = 0;
            while (true)
            {
                var count = await reader.ReadAsync(buffer.AsMemory(carry), token).ConfigureAwait(false);
                if (count == 0)
                {
                    if (carry != 0) throw new InvalidDataException("Git returned an incomplete ignored path.");
                    return;
                }
                var remaining = buffer.AsSpan(0, carry + count);
                while (remaining.IndexOf('\0') is var end && end >= 0)
                {
                    token.ThrowIfCancellationRequested();
                    visit(remaining[..end]);
                    remaining = remaining[(end + 1)..];
                }
                carry = remaining.Length;
                if (carry == buffer.Length) throw new InvalidDataException("An ignored path is too long to verify.");
                remaining.CopyTo(buffer);
            }
        }
        finally
        {
            ArrayPool<char>.Shared.Return(buffer);
        }
    }
}
