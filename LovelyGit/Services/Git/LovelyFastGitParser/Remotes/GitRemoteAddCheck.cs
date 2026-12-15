namespace ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Remotes;

// Git can remove a whole section, including keys added by another writer.
// Only authorize automatic cleanup of the simple section produced by remote add.
// Leave unfamiliar quoting, alternate syntax and extra settings for manual review.
internal static class GitRemoteAddCheck
{
    public static async Task<bool> IsUnchangedAsync(string gitDirectory, string name, string fetchUrl)
    {
        var header = $"[remote \"{name}\"]";
        var url = $"url = {fetchUrl}";
        var refspec = $"fetch = +refs/heads/*:refs/remotes/{name}/*";
        var inside = false;
        var found = false;
        var hasUrl = false;
        var hasRefspec = false;

        await foreach (var raw in File.ReadLinesAsync(Path.Combine(gitDirectory, "config")).ConfigureAwait(false))
        {
            var line = raw.AsSpan().Trim();
            if (line.IsEmpty) continue;
            if (line[0] == '[')
            {
                inside = line.SequenceEqual(header);
                if (inside)
                {
                    if (found) return false;
                    found = true;
                }
                else if (line.StartsWith("[remote", StringComparison.OrdinalIgnoreCase) &&
                         !GitRemoteConfigReader.TryReadRemoteSectionName(line, out _))
                {
                    return false;
                }
                continue;
            }

            if (!inside) continue;
            if (!hasUrl && line.SequenceEqual(url))
                hasUrl = true;
            else if (!hasRefspec && line.SequenceEqual(refspec))
                hasRefspec = true;
            else
                return false;
        }

        return hasUrl && hasRefspec;
    }
}
