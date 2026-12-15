using ExpressThat.LovelyGit.Services.Git.Cli;
using System.Text;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.WorkingTree.Models;

namespace ExpressThat.LovelyGit.Services.Git.WorkingTree;

internal sealed partial class ConflictResolutionService
{
    private readonly WorkingTreeIndexService _indexService;
    private readonly ConflictResolutionResponseCache _responseCache = new();

    public ConflictResolutionService(WorkingTreeIndexService indexService)
    {
        _indexService = indexService;
    }

    public async Task ResolveAsync(
        ResolveSavedCheckout resolve,
        string path,
        string expectedFingerprint,
        string? resultText,
        ConflictResolutionSource? source,
        bool deleteResult,
        CancellationToken cancellationToken)
    {
        path = WorkingTreePath.NormalizeRelative(path);
        cancellationToken.ThrowIfCancellationRequested();
        var paths = await resolve(cancellationToken).ConfigureAwait(false);
        var objectFormat = await GitRepositoryDiscovery.ReadObjectFormatAsync(
            paths.GitDirectory, cancellationToken)
            .ConfigureAwait(false);
        var entries = await ReadConflictEntriesAsync(
            paths.WorktreeGitDirectory, objectFormat, path, cancellationToken).ConfigureAwait(false);
        var edit = new ConflictResultWriter(resolve, paths, path, objectFormat, expectedFingerprint, _indexService);
        await edit.VerifyAsync(entries, cancellationToken).ConfigureAwait(false);

        var bytes = await SelectResultAsync(
            paths.GitDirectory,
            objectFormat,
            entries,
            resultText,
            source,
            deleteResult,
            cancellationToken).ConfigureAwait(false);
        await edit.ApplyAsync(bytes == null
            ? null
            : (file, token) => File.WriteAllBytesAsync(file, bytes, token), cancellationToken).ConfigureAwait(false);
        _responseCache.Invalidate(paths.WorkTreeDirectory, path);
    }

    private static async Task<byte[]?> SelectResultAsync(
        string gitDirectory,
        GitObjectFormat objectFormat,
        IReadOnlyDictionary<int, GitIndexEntry> entries,
        string? resultText,
        ConflictResolutionSource? source,
        bool deleteResult,
        CancellationToken cancellationToken)
    {
        var selectionCount = (deleteResult ? 1 : 0) + (source.HasValue ? 1 : 0) + (resultText != null ? 1 : 0);
        if (selectionCount != 1)
        {
            throw new InvalidOperationException("Choose exactly one conflict result.");
        }

        if (deleteResult)
        {
            return null;
        }

        if (resultText != null)
        {
            if (ContainsConflictMarkers(resultText))
            {
                throw new InvalidOperationException("Resolve every conflict marker before marking the file resolved.");
            }

            return Encoding.UTF8.GetBytes(resultText);
        }

        var stage = source switch
        {
            ConflictResolutionSource.Base => 1,
            ConflictResolutionSource.Ours => 2,
            ConflictResolutionSource.Theirs => 3,
            _ => throw new InvalidOperationException("A conflict result is required."),
        };
        if (!entries.TryGetValue(stage, out var entry))
        {
            return null;
        }

        using var objectStore = new GitObjectStore(gitDirectory, objectFormat);
        var data = await objectStore
            .ReadObjectWithoutCachingAsync(entry.ObjectId, cancellationToken)
            .ConfigureAwait(false);
        if (data.Kind != GitObjectKind.Blob)
        {
            throw new InvalidDataException($"Object is not a blob: {entry.ObjectId}");
        }
        return data.Data;
    }

    internal static bool ContainsConflictMarkers(ReadOnlySpan<char> text)
    {
        while (!text.IsEmpty)
        {
            var lineEnd = text.IndexOf('\n');
            var line = lineEnd < 0 ? text : text[..lineEnd];
            if (line.StartsWith("<<<<<<<", StringComparison.Ordinal)
                || line.StartsWith(">>>>>>>", StringComparison.Ordinal))
            {
                return true;
            }

            if (lineEnd < 0) break;
            text = text[(lineEnd + 1)..];
        }

        return false;
    }
}
