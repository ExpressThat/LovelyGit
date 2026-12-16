using ExpressThat.LovelyGit.Services.Git.CommitGraph.Details;
using ExpressThat.LovelyGit.Services.Git.CommitGraph.Models;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

namespace ExpressThat.LovelyGit.Services.Git.CommitGraph;

internal sealed class CommitDetailsBuilder
{
    private readonly LovelyGitRepository _repository;
    private readonly CommitChangeDetector _changeDetector;

    public CommitDetailsBuilder(LovelyGitRepository repository)
    {
        _repository = repository;
        _changeDetector = new CommitChangeDetector(new BlobLineAnalyzer(repository));
    }

    public async Task<CommitDetailsResponse> BuildAsync(
        GitCommit commit,
        GitCommit? comparisonParent,
        CancellationToken cancellationToken)
    {
        var comparison = await _repository.GetChangedTreeFilesAsync(comparisonParent?.TreeHash, commit.TreeHash, cancellationToken)
            .ConfigureAwait(false);
        var unavailable = false;
        List<CommitChangedFile> changedFiles;
        try
        {
            changedFiles = await _changeDetector.BuildChangedFilesAsync(
                comparison.ParentFiles, comparison.CurrentFiles, cancellationToken,
                CommitDetailsLineStatsPolicy.MaxFiles).ConfigureAwait(false);
        }
        catch (BlobReadException)
        {
            // Trees still describe the changed paths. Never publish partial totals.
            unavailable = true;
            changedFiles = await _changeDetector.BuildChangedFilesAsync(
                comparison.ParentFiles, comparison.CurrentFiles, cancellationToken,
                maxFilesWithLineStats: 0).ConfigureAwait(false);
        }

        return new CommitDetailsResponse
        {
            Hash = commit.Hash.ToString(),
            Parents = commit.ParentHashes.Select(parent => parent.ToString()).ToList(),
            Author = string.IsNullOrWhiteSpace(commit.AuthorName) ? "unknown" : commit.AuthorName,
            Email = commit.AuthorEmail,
            Date = commit.AuthorUnixSeconds,
            Subject = commit.Subject,
            Body = commit.Body,
            Message = commit.Body.Trim('\r', '\n'),
            Stats = new CommitStats
            {
                Additions = changedFiles.Aggregate(0u, (total, file) => total + file.Additions),
                Deletions = changedFiles.Aggregate(0u, (total, file) => total + file.Deletions),
            },
            ChangedFiles = changedFiles,
            HasLineStats = !unavailable && CommitDetailsLineStatsPolicy.ShouldCalculate(changedFiles.Count),
            HasUnavailableObjects = unavailable,
            SignatureKind = CommitGraphCommitMapper.MapSignatureKind(commit.SignatureKind),
        };
    }

}
