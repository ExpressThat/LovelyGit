namespace LovelyGit.Tests.Git.Tags;

// Read the fixture's files directly so assertions do not start Git processes.
// A loose tag overrides an older entry with the same name in packed-refs.
internal static class TagTestRefs
{
    public static Dictionary<string, string> Read(string repository)
    {
        const string prefix = "refs/tags/";
        var git = Path.Combine(repository, ".git");
        if (!Directory.Exists(git)) git = repository;
        Assert.True(File.Exists(Path.Combine(git, "HEAD")));
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        var packed = Path.Combine(git, "packed-refs");
        if (File.Exists(packed))
        {
            foreach (var line in File.ReadLines(packed))
            {
                var space = line.IndexOf(' ');
                if (space < 1 || !line.AsSpan(space + 1).StartsWith(prefix, StringComparison.Ordinal)) continue;
                result.Add(line[(space + 1 + prefix.Length)..], line[..space]);
            }
        }
        var tags = Path.Combine(git, prefix);
        if (Directory.Exists(tags))
        {
            foreach (var file in Directory.EnumerateFiles(tags, "*", SearchOption.AllDirectories))
            {
                var name = Path.GetRelativePath(tags, file).Replace(Path.DirectorySeparatorChar, '/');
                result[name] = File.ReadAllText(file).Trim();
            }
        }
        return result;
    }
}
