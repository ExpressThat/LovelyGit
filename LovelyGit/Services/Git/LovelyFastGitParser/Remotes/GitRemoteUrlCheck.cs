namespace ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Remotes;

// Confirm a conventional local URL without allocating URL strings or a remote
// list. A negative or ambiguous result always goes to Git's effective config.
internal sealed class GitRemoteUrlCheck(string target)
{
    private bool _inTarget;
    private bool _found;
    private bool _ambiguous;

    public static async ValueTask<bool> HasSimpleUrlAsync(
        string gitDirectory, string name, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var path = Path.Combine(gitDirectory, "config");
        if (!File.Exists(path)) return false;
        var check = new GitRemoteUrlCheck(name);
        await PooledTextLineReader.ReadAsync(
            path, check, static (line, state) => state.ReadLine(line), token).ConfigureAwait(false);
        return check._found && !check._ambiguous;
    }

    private void ReadLine(ReadOnlySpan<char> raw)
    {
        if (_ambiguous) return;
        var line = raw.Trim();
        if (line.IsEmpty || line[0] is '#' or ';') return;
        if (line[^1] == '\\')
        {
            _ambiguous = true;
            return;
        }
        if (line[0] == '[')
        {
            if (line.StartsWith("[include", StringComparison.OrdinalIgnoreCase) ||
                line.StartsWith("[extensions", StringComparison.OrdinalIgnoreCase))
                _ambiguous = true;
            _inTarget = GitRemoteConfigReader.TryReadRemoteSectionName(line, out var remote) &&
                !remote.Contains('\\') && remote.SequenceEqual(target);
            return;
        }
        if (!_inTarget) return;
        var equals = line.IndexOf('=');
        if (equals <= 0 || !line[..equals].Trim().Equals("url", StringComparison.OrdinalIgnoreCase)) return;
        var value = line[(equals + 1)..].Trim();
        if (value.IsEmpty || value.IndexOfAny('"', '#', ';') >= 0)
            _ambiguous = true;
        else
            _found = true;
    }
}
