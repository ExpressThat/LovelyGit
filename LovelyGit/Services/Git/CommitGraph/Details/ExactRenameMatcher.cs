using System.Runtime.InteropServices;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

namespace ExpressThat.LovelyGit.Services.Git.CommitGraph.Details;

internal static class ExactRenameMatcher
{
    public static List<ExactRenameIndexPair> Match(
        IReadOnlyList<GitTreeFile> deletedFiles,
        IReadOnlyList<GitTreeFile> addedFiles,
        CancellationToken cancellationToken)
    {
        if (deletedFiles.Count == 0 || addedFiles.Count == 0) return [];

        var deletedByBlob = BuildUniqueIndex(deletedFiles, cancellationToken);
        var addedByBlob = BuildUniqueIndex(addedFiles, cancellationToken);
        var matches = new List<ExactRenameIndexPair>(
            Math.Min(deletedFiles.Count, addedFiles.Count));
        for (var deletedIndex = 0; deletedIndex < deletedFiles.Count; deletedIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var key = ExactBlobKey.From(deletedFiles[deletedIndex]);
            if (deletedByBlob[key] != deletedIndex + 1
                || !addedByBlob.TryGetValue(key, out var encodedAddedIndex)
                || encodedAddedIndex <= 0)
            {
                continue;
            }

            matches.Add(new ExactRenameIndexPair(
                deletedIndex,
                encodedAddedIndex - 1));
        }

        return matches;
    }

    private static Dictionary<ExactBlobKey, int> BuildUniqueIndex(
        IReadOnlyList<GitTreeFile> files,
        CancellationToken cancellationToken)
    {
        var indexes = new Dictionary<ExactBlobKey, int>(files.Count);
        for (var index = 0; index < files.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var key = ExactBlobKey.From(files[index]);
            ref var encodedIndex = ref CollectionsMarshal.GetValueRefOrAddDefault(
                indexes,
                key,
                out var exists);
            encodedIndex = exists ? -1 : index + 1;
        }

        return indexes;
    }

    private readonly record struct ExactBlobKey(GitObjectId ObjectId, string Mode)
    {
        public static ExactBlobKey From(GitTreeFile file) =>
            new(file.ObjectId, file.Mode);
    }
}

internal readonly record struct ExactRenameIndexPair(
    int DeletedIndex,
    int AddedIndex);
