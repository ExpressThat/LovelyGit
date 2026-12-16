using ColorCode;
using ColorCode.Common;
using ColorCode.Compilation;
using ColorCode.Parsing;
using ExpressThat.LovelyGit.Services.Git.CommitGraph.Details;
using ExpressThat.LovelyGit.Services.Git.CommitGraph.Models;
using ExpressThat.LovelyGit.Services.Git.Diffing;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

namespace ExpressThat.LovelyGit.Services.Git.CommitGraph;

internal sealed partial class CommitFileDiffService : IDisposable
{
    private async Task<CommitFileDiffResponse> BuildCommitFileDiffAsync(
        CommitDetailsSource checkout,
        CommitDiffKey request,
        string? comparisonCommitHash,
        int parentIndex,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var key = new CommitDiffSourceKey(request.RepositoryId, checkout.Path, request.CommitHash,
            comparisonCommitHash, parentIndex, request.OldPath, request.Path);
        if (_sourceCache.GetRendered(key, request.ViewMode, request.IgnoreWhitespace) is { } ready)
        {
            await checkout.VerifyAsync(token).ConfigureAwait(false);
            return ready;
        }
        var found = _sourceCache.TryGet(key, out var source);
        if (!found)
        {
            source = await BuildCommitFileDiffSourceAsync(
                checkout, request.CommitHash, comparisonCommitHash, parentIndex, request.Path, request.OldPath, token)
                .ConfigureAwait(false);
        }
        var hasBundle = _sourceCache.TryGetCompressedSourceBundle(key, out var bundle);
        var response = BuildResponseFromSource(request.CommitHash, request.Path, request.ViewMode,
            request.IgnoreWhitespace, source, hasBundle ? bundle : null);

        // Do not publish source text, rendered views or bundles until the
        // original worktree is still present after the read and rendering.
        await checkout.VerifyAsync(token).ConfigureAwait(false);
        if (!found) _sourceCache.Set(key, source);
        _sourceCache.SetRendered(key, request.IgnoreWhitespace, response);
        if (!string.IsNullOrEmpty(response.CompactSourceBundleGzipBase64) && !hasBundle)
        {
            _sourceCache.SetCompressedSourceBundle(key, response.CompactSourceBundleGzipBase64);
        }
        return response;
    }

    private static async Task<CommitFileDiffSource> BuildCommitFileDiffSourceAsync(
        CommitDetailsSource checkout,
        string commitHash,
        string? comparisonCommitHash,
        int parentIndex,
        string path,
        string? oldPath,
        CancellationToken cancellationToken)
    {
        if (!GitObjectId.TryParse(commitHash, out var commitId))
        {
            throw new InvalidDataException("CommitHash is invalid.");
        }

        using var repository = await checkout.OpenObjectsAsync(cancellationToken)
            .ConfigureAwait(false);
        var commit = await repository.GetCommitAsync(commitId, cancellationToken).ConfigureAwait(false);
        var comparisonParent = await ResolveComparisonCommitAsync(
                repository,
                commit,
                comparisonCommitHash,
                parentIndex,
                cancellationToken)
            .ConfigureAwait(false);

        var oldFile = comparisonParent?.TreeHash is { } parentTree
            ? await repository.TryGetTreeFileAsync(parentTree, oldPath ?? path, cancellationToken)
                .ConfigureAwait(false)
            : null;
        var newFile = commit.TreeHash is { } currentTree
            ? await repository.TryGetTreeFileAsync(currentTree, path, cancellationToken)
                .ConfigureAwait(false)
            : null;
        if (oldFile == null && newFile == null)
        {
            throw new FileNotFoundException("Changed file not found in commit.", path);
        }

        var analyzer = new BlobLineAnalyzer(repository);
        var oldBlob = oldFile == null
            ? new BlobText(false, string.Empty)
            : await analyzer.ReadTextAsync(oldFile, cancellationToken).ConfigureAwait(false);
        var newBlob = newFile == null
            ? new BlobText(false, string.Empty)
            : await analyzer.ReadTextAsync(newFile, cancellationToken).ConfigureAwait(false);
        var isBinary = oldBlob.IsBinary || newBlob.IsBinary;
        var status = oldFile != null
            && newFile != null
            && !string.IsNullOrEmpty(oldPath)
            && !string.Equals(oldPath, path, StringComparison.Ordinal)
                ? "Renamed"
                : GetStatus(oldFile, newFile);

        if (isBinary)
        {
            return new CommitFileDiffSource
            {
                Status = status,
                IsBinary = true,
            };
        }

        var language = oldBlob.Text.Length + newBlob.Text.Length <= MaxSyntaxHighlightedCharacters
            ? ResolveLanguage(path)
            : null;

        return new CommitFileDiffSource
        {
            Status = status,
            IsBinary = false,
            OldText = oldBlob.Text,
            NewText = newBlob.Text,
            Language = language,
        };
    }

    internal static CommitFileDiffResponse BuildResponseFromSource(
        string commitHash,
        string path,
        CommitDiffViewMode viewMode,
        bool ignoreWhitespace,
        CommitFileDiffSource source,
        string? compressedSourceBundle = null)
    {
        if (source.IsBinary)
        {
            return new CommitFileDiffResponse
            {
                CommitHash = commitHash,
                Path = path,
                Status = source.Status,
                ViewMode = viewMode,
                IsBinary = true,
                HasDifferences = true,
            };
        }

        if (DiffInputGuard.ShouldUseVirtualText(source.OldText, source.NewText)
            || DiffInputGuard.ShouldUseFastDiff(source.OldText, source.NewText))
        {
            return ApplyFinalNewlineMetadata(
                CompactDiffPayloadBuilder.CompactIfUseful(LargeDiffPayloadBuilder.Build(
                    commitHash,
                    path,
                    source.Status,
                    viewMode,
                    ignoreWhitespace,
                    source.OldText,
                    source.NewText,
                    compressedSourceBundle)),
                source);
        }

        var response = viewMode == CommitDiffViewMode.SideBySide
            ? BuildSideBySideResponse(
                commitHash,
                path,
                source.Status,
                source.OldText,
                source.NewText,
                source.Language,
                ignoreWhitespace)
            : BuildCombinedResponse(
                commitHash,
                path,
                source.Status,
                source.OldText,
                source.NewText,
                source.Language,
                ignoreWhitespace);
        return ApplyFinalNewlineMetadata(
            CompactDiffPayloadBuilder.CompactIfUseful(response),
            source);
    }

    private static CommitFileDiffResponse BuildSideBySideResponse(
        string commitHash,
        string path,
        string status,
        string oldText,
        string newText,
        ILanguage? language,
        bool ignoreWhitespace)
    {
        var model = LineDiffEngine.Build(oldText, newText, ignoreWhitespace);
        var syntaxSpanBuilder = SyntaxSpanBuilder.Create(
            language,
            oldText.Length + newText.Length,
            MaxSyntaxHighlightedCharacters,
            MaxSyntaxHighlightedLineLength);
        var lines = new List<CommitFileDiffLine>(model.Rows.Count);
        foreach (var row in model.Rows)
        {
            var oldLineText = row.OldIndex is int oldIndex ? model.OldLines[oldIndex] : string.Empty;
            var newLineText = row.NewIndex is int newIndex ? model.NewLines[newIndex] : string.Empty;
            var changeSpans = LineDiffRendering.ChangeSpans(oldLineText, newLineText, row);

            lines.Add(new CommitFileDiffLine(
                syntaxSpans: [],
                changeSpans: [],
                oldSyntaxSpans: BuildSyntaxSpans(oldLineText, syntaxSpanBuilder),
                newSyntaxSpans: BuildSyntaxSpans(newLineText, syntaxSpanBuilder),
                oldChangeSpans: changeSpans.Old,
                newChangeSpans: changeSpans.New)
            {
                OldLineNumber = row.OldIndex + 1,
                NewLineNumber = row.NewIndex + 1,
                OldText = oldLineText,
                NewText = newLineText,
                ChangeType = LineDiffRendering.ChangeType(row),
            });
        }

        return new CommitFileDiffResponse
        {
            CommitHash = commitHash,
            Path = path,
            Status = status,
            ViewMode = CommitDiffViewMode.SideBySide,
            IsBinary = false,
            HasDifferences = model.HasDifferences,
            Lines = lines,
        };
    }

}
