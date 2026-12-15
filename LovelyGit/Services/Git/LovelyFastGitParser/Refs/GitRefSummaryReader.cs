namespace ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Refs;

internal static class GitRefSummaryReader
{
    public static async Task<GitRefSummary> ReadAsync(
        string gitDirectory,
        GitObjectFormat objectFormat,
        int maxTags,
        CancellationToken cancellationToken,
        bool includeHead = true)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var looseRefs = await GitLooseRefFileEnumerator.ReadSummaryRefsAsync(
            gitDirectory,
            objectFormat,
            maxTags,
            cancellationToken).ConfigureAwait(false);
        var refs = new List<GitRef>(looseRefs.Count + 1);
        var packedRefsPath = Path.Combine(gitDirectory, "packed-refs");
        var seenFullNames = File.Exists(packedRefsPath)
            ? new HashSet<string>(looseRefs.Count, StringComparer.Ordinal)
            : null;
        var remotePrefixes = new HashSet<string>(StringComparer.Ordinal);
        var tagCount = 0;
        foreach (var file in looseRefs)
        {
            cancellationToken.ThrowIfCancellationRequested();
            AddRef(refs, seenFullNames, remotePrefixes, file.FullName, file.Target, maxTags, ref tagCount);
        }
        if (seenFullNames != null)
        {
            await ReadPackedRefsAsync(
                    packedRefsPath,
                    objectFormat,
                    refs,
                    seenFullNames,
                    remotePrefixes,
                    maxTags,
                    tagCount,
                    cancellationToken)
                .ConfigureAwait(false);
        }
        await ReadStashRefAsync(gitDirectory, objectFormat, refs, cancellationToken).ConfigureAwait(false);
        var currentBranchName = includeHead
            ? await GitRefReader.ResolveHeadBranchNameAsync(gitDirectory, cancellationToken).ConfigureAwait(false)
            : null;

        var orderedPrefixes = remotePrefixes.ToArray();
        Array.Sort(orderedPrefixes, StringComparer.Ordinal);
        refs.Sort(static (left, right) =>
        {
            var kind = ((int)left.Kind).CompareTo((int)right.Kind);
            return kind != 0 ? kind : string.Compare(left.Name, right.Name, StringComparison.Ordinal);
        });
        return new GitRefSummary(
            currentBranchName,
            orderedPrefixes,
            refs);
    }

    private static async Task ReadPackedRefsAsync(
        string packedRefsPath,
        GitObjectFormat objectFormat,
        List<GitRef> refs,
        HashSet<string> seenFullNames,
        HashSet<string> remotePrefixes,
        int maxTags,
        int tagCount,
        CancellationToken cancellationToken)
    {
        var state = new PackedRefParseState(
            objectFormat,
            refs,
            seenFullNames,
            remotePrefixes,
            maxTags,
            tagCount);
        await PooledTextLineReader.ReadAsync(
                packedRefsPath,
                state,
                static (line, parseState) => parseState.ProcessLine(line),
                cancellationToken)
            .ConfigureAwait(false);
    }

    private static async Task ReadStashRefAsync(
        string gitDirectory,
        GitObjectFormat objectFormat,
        List<GitRef> refs,
        CancellationToken cancellationToken)
    {
        var stashPath = Path.Combine(gitDirectory, "refs", "stash");
        if (!File.Exists(stashPath))
        {
            return;
        }

        var text = (await File.ReadAllTextAsync(stashPath, cancellationToken).ConfigureAwait(false)).Trim();
        if (GitObjectId.TryParse(text, objectFormat, out var id))
        {
            refs.Add(new GitRef("stash", id, GitRefKind.Stash));
        }
    }

    private static void AddRef(
        List<GitRef> refs,
        HashSet<string>? seenFullNames,
        HashSet<string> remotePrefixes,
        string fullName,
        GitObjectId target,
        int maxTags,
        ref int tagCount)
    {
        var kind = GitRefReader.GetRefKind(fullName);
        if (kind == GitRefKind.Tag && tagCount++ >= maxTags)
        {
            return;
        }

        if (kind is not (GitRefKind.Head or GitRefKind.Remote or GitRefKind.Tag))
        {
            return;
        }

        seenFullNames?.Add(fullName);
        var name = GitRefReader.GetDisplayRefName(fullName, kind);
        refs.Add(new GitRef(name, target, kind));
        if (kind == GitRefKind.Remote)
        {
            AddRemotePrefix(remotePrefixes, name);
        }
    }

    private static void AddRemotePrefix(HashSet<string> remotePrefixes, string displayName)
    {
        var slashIndex = displayName.IndexOf('/', StringComparison.Ordinal);
        if (slashIndex > 0)
        {
            remotePrefixes.Add(displayName[..slashIndex]);
        }
    }

    private sealed class PackedRefParseState(
        GitObjectFormat objectFormat,
        List<GitRef> refs,
        HashSet<string> seenFullNames,
        HashSet<string> remotePrefixes,
        int maxTags,
        int tagCount)
    {
        private int _tagCount = tagCount;

        public void ProcessLine(ReadOnlySpan<char> rawLine)
        {
            var line = rawLine.Trim();
            if (line.IsEmpty || line[0] is '#' or '^') return;
            var spaceIndex = line.IndexOf(' ');
            if (spaceIndex <= 0) return;

            var fullName = line[(spaceIndex + 1)..];
            var kind = GitRefReader.GetRefKind(fullName);
            if (kind == GitRefKind.Tag && _tagCount >= maxTags) return;
            if (kind is not (GitRefKind.Head or GitRefKind.Remote or GitRefKind.Tag)) return;
            if (seenFullNames.GetAlternateLookup<ReadOnlySpan<char>>().Contains(fullName) ||
                !GitObjectId.TryParse(line[..spaceIndex], objectFormat, out var id)) return;

            AddRef(
                refs,
                seenFullNames,
                remotePrefixes,
                fullName.ToString(),
                id,
                maxTags,
                ref _tagCount);
        }
    }
}

internal sealed record GitRefSummary(
    string? CurrentBranchName,
    IReadOnlyList<string> RemotePrefixes,
    IReadOnlyList<GitRef> Refs);
