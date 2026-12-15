using ExpressThat.LovelyGit.Services.Git.WorkingTree.Models;

namespace ExpressThat.LovelyGit.Services.Git.WorkingTree;

internal sealed partial class GitIndexStatusScanner
{
    private static bool TryAddWorkTreeChange(
        WorkingTreeChangesResponse response,
        GitIndexStatusEntry entry,
        string workTreeDirectory,
        DateTime indexModifiedUtc)
    {
        if (entry.SkipWorkTree || entry.AssumeUnchanged) return true;

        // Gitlinks, symbolic links and intent-to-add entries require Git's mode semantics.
        const uint typeMask = 0xf000;
        const uint regularFile = 0x8000;
        if (entry.IntentToAdd || (entry.Mode & typeMask) != regularFile) return false;

        var path = Path.Combine(workTreeDirectory, entry.Path.Replace('/', Path.DirectorySeparatorChar));
        var info = new FileInfo(path);
        if (!info.Exists)
        {
            response.Unstaged.Add(Create(entry.Path, "Deleted", WorkingTreeChangeGroup.Unstaged));
            return true;
        }

        if ((info.Attributes & FileAttributes.ReparsePoint) != 0) return false;
        if (entry.FileSize != info.Length)
        {
            // Git can store a zero size to force a content check after an index write.
            if (entry.FileSize == 0) return false;
            response.Unstaged.Add(Create(entry.Path, "Modified", WorkingTreeChangeGroup.Unstaged));
            return true;
        }

        // Equal sizes with changed timestamps can be content edits or just touches.
        // A timestamp colliding with the index write also needs Git's content check.
        return info.LastWriteTimeUtc == entry.ModifiedUtc && entry.ModifiedUtc < indexModifiedUtc;
    }
}
