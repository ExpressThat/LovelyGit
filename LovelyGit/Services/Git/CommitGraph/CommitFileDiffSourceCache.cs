using ExpressThat.LovelyGit.Services.Git.CommitGraph.Models;
using ExpressThat.LovelyGit.Services.Git.Diffing;

namespace ExpressThat.LovelyGit.Services.Git.CommitGraph;

internal readonly record struct CommitDiffSourceKey(
    Guid RepositoryId, string RepositoryPath, string CommitHash, string? ComparisonCommitHash,
    int ParentIndex, string? OldPath, string Path);

internal sealed class CommitFileDiffSourceCache
{
    private const int MaximumCharacters = 2_000_000;
    private readonly object _gate = new();
    private CommitDiffSourceKey? _key;
    private CommitFileDiffService.CommitFileDiffSource? _source;
    private ReusableDiffPayload? _rendered;
    private bool _ignoreWhitespace;
    private CommitDiffSourceKey? _bundleKey;
    private string? _compressedSourceBundle;

    public bool TryGet(CommitDiffSourceKey key, out CommitFileDiffService.CommitFileDiffSource source)
    {
        lock (_gate)
        {
            source = _source!;
            return _source != null && _key == key;
        }
    }

    public void Set(CommitDiffSourceKey key, CommitFileDiffService.CommitFileDiffSource source)
    {
        var retain = source.OldText.Length + source.NewText.Length <= MaximumCharacters;
        lock (_gate)
        {
            if (_bundleKey != key)
            {
                _bundleKey = null;
                _compressedSourceBundle = null;
            }
            _rendered = null;
            _key = retain ? key : null;
            _source = retain ? source : null;
        }
    }

    public CommitFileDiffResponse? GetRendered(CommitDiffSourceKey key, CommitDiffViewMode mode, bool ignoreWhitespace)
    {
        ReusableDiffPayload? payload;
        lock (_gate)
        {
            payload = _key == key && _ignoreWhitespace == ignoreWhitespace ? _rendered : null;
        }
        return payload?.ForView(mode);
    }

    public void SetRendered(CommitDiffSourceKey key, bool ignoreWhitespace, CommitFileDiffResponse response)
    {
        var payload = ReusableDiffPayload.Capture(response);
        lock (_gate)
        {
            if (_key != key) return;
            _rendered = payload;
            _ignoreWhitespace = ignoreWhitespace;
        }
    }

    public bool TryGetCompressedSourceBundle(CommitDiffSourceKey key, out string bundle)
    {
        lock (_gate)
        {
            bundle = _compressedSourceBundle!;
            return bundle != null && _bundleKey == key;
        }
    }

    public void SetCompressedSourceBundle(CommitDiffSourceKey key, string bundle)
    {
        if (bundle.Length > MaximumCharacters) return;
        lock (_gate)
        {
            _bundleKey = key;
            _compressedSourceBundle = bundle;
        }
    }

    public void Clear()
    {
        lock (_gate)
        {
            _rendered = null;
            _key = null;
            _source = null;
            _bundleKey = null;
            _compressedSourceBundle = null;
        }
    }
}
