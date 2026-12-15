using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Worktrees;

namespace ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Refs;

internal static class GitHeadReader
{
    public static async Task<GitObjectId?> ResolveAsync(
        string gitDirectory,
        GitObjectFormat objectFormat,
        CancellationToken cancellationToken) =>
        await ResolveAsync(gitDirectory, gitDirectory, objectFormat, cancellationToken)
            .ConfigureAwait(false);

    public static async Task<GitObjectId?> ResolveAsync(
        string headGitDirectory,
        string commonGitDirectory,
        GitObjectFormat objectFormat,
        CancellationToken cancellationToken) =>
        (await ReadAsync(
                headGitDirectory,
                commonGitDirectory,
                objectFormat,
                cancellationToken)
            .ConfigureAwait(false)).Target;

    public static async Task<GitHeadState> ReadAsync(
        string headGitDirectory,
        string commonGitDirectory,
        GitObjectFormat objectFormat,
        CancellationToken cancellationToken,
        bool forCommitEdit = false)
    {
        var text = GitWorktreeMetadata.ReadHead(headGitDirectory, current: true, cancellationToken);
        var head = ParseHead(text, objectFormat, out var reference);
        if (reference == null) return head;
        if (forCommitEdit && head.BranchName == null)
            throw new InvalidOperationException("Check out a local branch before editing this commit.");
        var target = await ResolveRefAsync(commonGitDirectory, reference, objectFormat, cancellationToken)
            .ConfigureAwait(false);
        return head with { Target = target };
    }

    // Resolve against the graph's existing refs, taking both the branch label
    // and the lookup key from the same worktree HEAD even during a checkout.
    internal static GitHeadState ReadForGraph(
        string text, GitObjectFormat format, IReadOnlyDictionary<string, GitRawRef> refs)
    {
        var head = ParseHead(text, format, out var reference);
        return reference != null && refs.TryGetValue(reference, out var value)
            ? head with { Target = value.Target }
            : head;
    }

    internal static string? ReadBranchName(string directory, CancellationToken token)
    {
        var text = GitWorktreeMetadata.ReadHead(directory, current: true, token);
        return RepositoryRootCheck.IsValidSymbolicHead(text) ? BranchName(text) : null;
    }

    private static GitHeadState ParseHead(string text, GitObjectFormat format, out string? reference)
    {
        reference = null;
        if (!RepositoryRootCheck.IsValidSymbolicHead(text))
            return GitObjectId.TryParse(text, format, out var detached)
                ? new GitHeadState(null, detached)
                : default;

        reference = text["ref: ".Length..];
        return new GitHeadState(BranchName(text), null);
    }

    private static string? BranchName(string text)
    {
        const string prefix = "ref: refs/heads/";
        return text.StartsWith(prefix, StringComparison.Ordinal) ? text[prefix.Length..] : null;
    }

    public static async Task<GitObjectId?> ResolveRefAsync(
        string gitDirectory,
        string refName,
        GitObjectFormat objectFormat,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!TryGetLooseRefPath(gitDirectory, refName, out var looseRefPath))
        {
            return null;
        }

        if (File.Exists(looseRefPath))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (GitLooseRefReader.TryReadObjectId(looseRefPath, objectFormat, out var looseId))
                return looseId;
            // Existing malformed loose refs still mask their packed copies.
            if (File.Exists(looseRefPath)) return null;
        }

        return await GitPackedRefLookup.FindAsync(
                gitDirectory,
                refName,
                objectFormat,
                cancellationToken)
            .ConfigureAwait(false);
    }

    private static bool TryGetLooseRefPath(
        string gitDirectory,
        string refName,
        out string path)
    {
        path = string.Empty;
        if (!RepositoryRootCheck.IsValidRefName(refName))
        {
            return false;
        }

        try
        {
            var root = Path.GetFullPath(gitDirectory) + Path.DirectorySeparatorChar;
            path = Path.GetFullPath(Path.Combine(
                root,
                refName.Replace('/', Path.DirectorySeparatorChar)));
            var comparison = OperatingSystem.IsWindows()
                ? StringComparison.OrdinalIgnoreCase
                : StringComparison.Ordinal;
            return path.StartsWith(root, comparison);
        }
        catch (Exception exception) when (
            exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }
    }
}

internal readonly record struct GitHeadState(string? BranchName, GitObjectId? Target)
{
    internal string ReviewReference => BranchName == null ? "HEAD" : $"refs/heads/{BranchName}";
}
