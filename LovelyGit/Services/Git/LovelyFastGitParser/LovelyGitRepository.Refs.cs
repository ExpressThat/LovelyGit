using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Refs;

namespace ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

internal sealed partial class LovelyGitRepository : IDisposable
{
    private static void AddRef(Dictionary<GitObjectId, List<GitCommitRef>> map, GitObjectId id, string name, GitRefKind kind)
    {
        if (!map.TryGetValue(id, out var refs))
        {
            refs = new List<GitCommitRef>();
            map[id] = refs;
        }

        // OpenAsync visits each full ref name once. Removing the namespace
        // prefix preserves uniqueness within each kind, even on shared tips.
        refs.Add(new GitCommitRef(name, kind));
    }

    private static void AddRemotePrefix(HashSet<string> remotePrefixes, string displayName)
    {
        var slashIndex = displayName.IndexOf('/');
        if (slashIndex <= 0)
        {
            return;
        }

        var remoteName = displayName[..slashIndex];
        if (!remoteName.Equals("HEAD", StringComparison.Ordinal))
        {
            remotePrefixes.Add(remoteName);
        }
    }
}
