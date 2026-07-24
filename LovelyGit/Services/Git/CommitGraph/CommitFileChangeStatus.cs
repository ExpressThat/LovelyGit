namespace ExpressThat.LovelyGit.Services.Git.CommitGraph;

internal static class CommitFileChangeStatus
{
    private const string SymbolicLinkMode = "120000";
    private const string SubmoduleMode = "160000";

    public static string Get(string? oldMode, string? newMode)
    {
        if (oldMode == null)
        {
            return "Added";
        }

        if (newMode == null)
        {
            return "Deleted";
        }

        if (string.Equals(oldMode, newMode, StringComparison.Ordinal))
        {
            return "Modified";
        }

        if (IsMode(oldMode, SubmoduleMode) || IsMode(newMode, SubmoduleMode))
        {
            return "SubmoduleChanged";
        }

        if (IsMode(oldMode, SymbolicLinkMode) || IsMode(newMode, SymbolicLinkMode))
        {
            return "SymlinkChanged";
        }

        return IsBlobMode(oldMode) && IsBlobMode(newMode)
            ? "ModeChanged"
            : "TypeChanged";
    }

    private static bool IsBlobMode(string mode) =>
        mode is "100644" or "100755";

    private static bool IsMode(string mode, string expected) =>
        string.Equals(mode, expected, StringComparison.Ordinal);
}
