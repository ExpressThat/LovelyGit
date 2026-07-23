using ExpressThat.LovelyGit.Services.Git.CommitGraph.Models;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

namespace ExpressThat.LovelyGit.Services.Git.CommitGraph.Details;

internal sealed class CommitChangeDetector
{
    private readonly BlobLineAnalyzer _blobLineAnalyzer;

    public CommitChangeDetector(BlobLineAnalyzer blobLineAnalyzer)
    {
        _blobLineAnalyzer = blobLineAnalyzer;
    }

    public async Task<List<CommitChangedFile>> BuildChangedFilesAsync(
        IReadOnlyDictionary<string, GitTreeFile> parentFiles,
        IReadOnlyDictionary<string, GitTreeFile> currentFiles,
        CancellationToken cancellationToken,
        int maxFilesWithLineStats = int.MaxValue)
    {
        var changedFiles = new List<ChangedFileWorkItem>(Math.Max(parentFiles.Count, currentFiles.Count));
        var deletedFiles = new List<GitTreeFile>();
        var addedFiles = new List<GitTreeFile>();

        foreach (var (path, parentFile) in parentFiles)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!currentFiles.TryGetValue(path, out var currentFile))
            {
                deletedFiles.Add(parentFile);
                continue;
            }

            if (parentFile.ObjectId == currentFile.ObjectId && parentFile.Mode == currentFile.Mode)
            {
                continue;
            }

            var status = IsSameFileKind(parentFile, currentFile) ? "Modified" : "TypeChanged";
            changedFiles.Add(ChangedFileWorkItem.Compared(
                    status,
                    currentFile.Path,
                    parentFile,
                    currentFile));
        }

        foreach (var (path, currentFile) in currentFiles)
        {
            if (!parentFiles.ContainsKey(path))
            {
                addedFiles.Add(currentFile);
            }
        }

        AddUnmatchedFilesAndExactRenames(
            changedFiles,
            deletedFiles,
            addedFiles,
            cancellationToken);
        changedFiles.Sort(static (left, right) => StringComparer.Ordinal.Compare(left.Path, right.Path));
        if (changedFiles.Count > maxFilesWithLineStats)
        {
            return changedFiles.Select(BuildMetadataOnlyFile).ToList();
        }

        var results = new CommitChangedFile[changedFiles.Count];
        await Parallel.ForEachAsync(
                Enumerable.Range(0, changedFiles.Count),
                cancellationToken,
                async (index, itemCancellationToken) =>
                {
                    var item = changedFiles[index];
                    results[index] = item.Kind switch
                    {
                        ChangedFileKind.Compared => await BuildComparedFileAsync(
                                item.Status,
                                item.Path,
                                item.OldFile,
                                item.NewFile,
                                itemCancellationToken)
                            .ConfigureAwait(false),
                        ChangedFileKind.Added => await BuildAddedFileAsync(item.NewFile, itemCancellationToken)
                            .ConfigureAwait(false),
                        ChangedFileKind.Deleted => await BuildDeletedFileAsync(item.OldFile, itemCancellationToken)
                            .ConfigureAwait(false),
                        ChangedFileKind.Renamed => await BuildRenamedFileAsync(
                                item.OldFile,
                                item.NewFile,
                                itemCancellationToken)
                            .ConfigureAwait(false),
                        _ => throw new InvalidOperationException("Unknown changed file work item kind."),
                    };
                })
            .ConfigureAwait(false);

        return [.. results];
    }

    private static CommitChangedFile BuildMetadataOnlyFile(ChangedFileWorkItem item)
    {
        return new CommitChangedFile
        {
            Path = item.Path,
            OldPath = item.Kind == ChangedFileKind.Renamed ? item.OldFile.Path : null,
            Status = item.Status,
        };
    }

    private static void AddUnmatchedFilesAndExactRenames(
        List<ChangedFileWorkItem> changedFiles,
        IReadOnlyList<GitTreeFile> deletedFiles,
        IReadOnlyList<GitTreeFile> addedFiles,
        CancellationToken cancellationToken)
    {
        var matches = ExactRenameMatcher.Match(deletedFiles, addedFiles, cancellationToken);
        var matchedDeleted = new bool[deletedFiles.Count];
        var matchedAdded = new bool[addedFiles.Count];
        foreach (var match in matches)
        {
            matchedDeleted[match.DeletedIndex] = true;
            matchedAdded[match.AddedIndex] = true;
            changedFiles.Add(ChangedFileWorkItem.Renamed(
                deletedFiles[match.DeletedIndex],
                addedFiles[match.AddedIndex]));
        }

        for (var index = 0; index < deletedFiles.Count; index++)
            if (!matchedDeleted[index]) changedFiles.Add(ChangedFileWorkItem.Deleted(deletedFiles[index]));
        for (var index = 0; index < addedFiles.Count; index++)
            if (!matchedAdded[index]) changedFiles.Add(ChangedFileWorkItem.Added(addedFiles[index]));
    }

    private async Task<CommitChangedFile> BuildComparedFileAsync(
        string status,
        string path,
        GitTreeFile oldFile,
        GitTreeFile newFile,
        CancellationToken cancellationToken)
    {
        var oldBlob = await _blobLineAnalyzer.AnalyzeAsync(oldFile, cancellationToken).ConfigureAwait(false);
        var newBlob = await _blobLineAnalyzer.AnalyzeAsync(newFile, cancellationToken).ConfigureAwait(false);
        var stats = BlobLineAnalyzer.CalculateLineStats(oldBlob, newBlob);
        return new CommitChangedFile
        {
            Path = path,
            Status = status,
            Additions = stats.Additions,
            Deletions = stats.Deletions,
            IsBinary = oldBlob.IsBinary || newBlob.IsBinary,
        };
    }

    private async Task<CommitChangedFile> BuildAddedFileAsync(
        GitTreeFile file,
        CancellationToken cancellationToken)
    {
        var blob = await _blobLineAnalyzer.SummarizeAsync(file, cancellationToken).ConfigureAwait(false);
        return new CommitChangedFile
        {
            Path = file.Path,
            Status = "Added",
            Additions = blob.IsBinary ? 0u : (uint)blob.LineCount,
            Deletions = 0,
            IsBinary = blob.IsBinary,
        };
    }

    private async Task<CommitChangedFile> BuildDeletedFileAsync(
        GitTreeFile file,
        CancellationToken cancellationToken)
    {
        var blob = await _blobLineAnalyzer.SummarizeAsync(file, cancellationToken).ConfigureAwait(false);
        return new CommitChangedFile
        {
            Path = file.Path,
            Status = "Deleted",
            Additions = 0,
            Deletions = blob.IsBinary ? 0u : (uint)blob.LineCount,
            IsBinary = blob.IsBinary,
        };
    }

    private async Task<CommitChangedFile> BuildRenamedFileAsync(
        GitTreeFile oldFile,
        GitTreeFile newFile,
        CancellationToken cancellationToken)
    {
        var blob = await _blobLineAnalyzer.SummarizeAsync(newFile, cancellationToken).ConfigureAwait(false);
        return new CommitChangedFile
        {
            Path = newFile.Path,
            OldPath = oldFile.Path,
            Status = "Renamed",
            IsBinary = blob.IsBinary,
        };
    }

    private static bool IsSameFileKind(GitTreeFile left, GitTreeFile right)
    {
        return IsSymlink(left) == IsSymlink(right) && IsSubmodule(left) == IsSubmodule(right);
    }

    private static bool IsSymlink(GitTreeFile file) => file.Mode == "120000";

    private static bool IsSubmodule(GitTreeFile file) => file.Mode == "160000";

}
