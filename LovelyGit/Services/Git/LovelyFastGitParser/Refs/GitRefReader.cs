namespace ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Refs;

internal static partial class GitRefReader
{
    public const int DefaultTagLimit = 500;

    private static async Task<Snapshot> LoadRefsCoreAsync(
        string gitDirectory,
        GitObjectFormat objectFormat,
        int maxTags,
        IReadOnlyList<GitLooseRefFile> looseRefs,
        string looseHash,
        CancellationToken cancellationToken)
    {
        var refs = new Dictionary<string, GitRawRef>(looseRefs.Count, StringComparer.Ordinal);
        var tagCount = 0;
        foreach (var file in looseRefs)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var kind = GetRefKind(file.FullName);
            if (kind == GitRefKind.Tag) tagCount++;
            refs[file.FullName] = new GitRawRef(
                file.Target,
                null,
                RequiresPeeling: kind == GitRefKind.Tag);
        }

        var packedRefsPath = Path.Combine(gitDirectory, "packed-refs");
        string? packedHash = null;
        if (File.Exists(packedRefsPath))
        {
            packedHash = await GitPackedRefDictionaryReader.ReadAsync(
                    packedRefsPath,
                    objectFormat,
                    refs,
                    maxTags,
                    tagCount,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        var stashHash = await GitStashRefReader.LoadAsync(gitDirectory, objectFormat, refs, cancellationToken)
            .ConfigureAwait(false);
        return new Snapshot(refs, new RefContents(looseHash, packedHash, stashHash));
    }

    public static Task<string?> ResolveHeadBranchNameAsync(
        string gitDirectory,
        CancellationToken cancellationToken) =>
        Task.FromResult(GitHeadReader.ReadBranchName(gitDirectory, cancellationToken));

    public static GitRefKind GetRefKind(string fullName) => GetRefKind(fullName.AsSpan());

    public static GitRefKind GetRefKind(ReadOnlySpan<char> fullName)
    {
        if (fullName.StartsWith("refs/heads/", StringComparison.Ordinal))
        {
            return GitRefKind.Head;
        }

        if (fullName.StartsWith("refs/remotes/", StringComparison.Ordinal))
        {
            return GitRefKind.Remote;
        }

        if (fullName.StartsWith("refs/tags/", StringComparison.Ordinal))
        {
            return GitRefKind.Tag;
        }

        return fullName.Equals("refs/stash", StringComparison.Ordinal) ||
               fullName.StartsWith("refs/stash@{", StringComparison.Ordinal)
            ? GitRefKind.Stash
            : GitRefKind.Other;
    }

    public static string GetDisplayRefName(string fullName, GitRefKind kind)
    {
        return kind switch
        {
            GitRefKind.Head => fullName["refs/heads/".Length..],
            GitRefKind.Remote => fullName["refs/remotes/".Length..],
            GitRefKind.Tag => fullName["refs/tags/".Length..],
            GitRefKind.Stash => fullName.Equals("refs/stash", StringComparison.Ordinal)
                ? "stash"
                : fullName["refs/".Length..],
            _ => fullName,
        };
    }
}

internal readonly record struct GitRawRef(
    GitObjectId Target,
    GitObjectId? PeeledTarget,
    bool RequiresPeeling);
