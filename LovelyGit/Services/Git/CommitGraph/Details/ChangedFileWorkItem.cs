using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

namespace ExpressThat.LovelyGit.Services.Git.CommitGraph.Details;

internal enum ChangedFileKind
{
    Compared,
    Added,
    Deleted,
    Renamed,
}

internal readonly record struct ChangedFileWorkItem(
    ChangedFileKind Kind,
    string Status,
    string Path,
    GitTreeFile OldFile,
    GitTreeFile NewFile)
{
    public static ChangedFileWorkItem Compared(
        string status,
        string path,
        GitTreeFile oldFile,
        GitTreeFile newFile)
    {
        return new ChangedFileWorkItem(ChangedFileKind.Compared, status, path, oldFile, newFile);
    }

    public static ChangedFileWorkItem Added(GitTreeFile file)
    {
        return new ChangedFileWorkItem(ChangedFileKind.Added, "Added", file.Path, file, file);
    }

    public static ChangedFileWorkItem Deleted(GitTreeFile file)
    {
        return new ChangedFileWorkItem(ChangedFileKind.Deleted, "Deleted", file.Path, file, file);
    }

    public static ChangedFileWorkItem Renamed(GitTreeFile oldFile, GitTreeFile newFile)
    {
        return new ChangedFileWorkItem(
            ChangedFileKind.Renamed,
            "Renamed",
            newFile.Path,
            oldFile,
            newFile);
    }
}
