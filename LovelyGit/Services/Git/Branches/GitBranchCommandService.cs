using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.Tags;

namespace ExpressThat.LovelyGit.Services.Git.Branches;

internal sealed partial class GitBranchCommandService
{
    private readonly GitOperationService _operations;

    public GitBranchCommandService(GitCliService gitCliService)
    {
        _operations = new GitOperationService(gitCliService);
    }

    public Task CreateAsync(
        ResolveSavedCheckout resolve,
        string branchName,
        string? startPoint,
        CancellationToken cancellationToken)
    {
        var arguments = new List<string>
        {
            "switch",
            "--quiet",
            "--create",
            NormalizeBranchName(branchName),
        };
        if (!string.IsNullOrWhiteSpace(startPoint))
        {
            arguments.Add(NormalizeStartPoint(startPoint));
        }

        return RunAsync(
            resolve,
            "Create branch",
            arguments,
            "Choose a unique valid branch name and verify the start point exists.",
            cancellationToken);
    }

    public Task CreateBranchAsync(
        ResolveSavedCheckout resolve,
        string branchName,
        string startPoint,
        CancellationToken cancellationToken) =>
        RunAsync(
            resolve,
            "Create branch",
            ["branch", "--", NormalizeBranchName(branchName), NormalizeStartPoint(startPoint)],
            "Choose a unique valid branch name and verify the target commit exists.",
            cancellationToken);

    public Task CreateBranchFromTagAsync(
        ResolveSavedCheckout resolve,
        string branchName,
        string tagName,
        CancellationToken cancellationToken) =>
        RunAsync(
            resolve,
            "Create branch from tag",
            ["branch", "--", NormalizeBranchName(branchName), "refs/tags/" + NormalizeTagName(tagName)],
            "Choose a unique branch name and verify the tag still exists.",
            cancellationToken);

    public Task RenameBranchAsync(
        ResolveSavedCheckout resolve,
        string branchName,
        string newBranchName,
        CancellationToken cancellationToken) =>
        RunAsync(
            resolve,
            "Rename branch",
            ["branch", "--move", NormalizeBranchName(branchName), NormalizeBranchName(newBranchName)],
            "Choose a unique valid branch name and try again.",
            cancellationToken);

    public Task DeleteBranchAsync(
        ResolveSavedCheckout resolve,
        string branchName,
        bool force,
        CancellationToken cancellationToken) =>
        RunAsync(
            resolve,
            "Delete branch",
            ["branch", force ? "-D" : "-d", "--", NormalizeBranchName(branchName)],
            force
                ? "Switch away from this branch before deleting it."
                : "Only merged branches can be safely deleted. Enable force delete only if its commits are no longer needed.",
            cancellationToken);

    private async Task RunAsync(
        ResolveSavedCheckout resolve,
        string operationName,
        IReadOnlyList<string> arguments,
        string recoveryHint,
        CancellationToken cancellationToken,
        string? remote = null,
        GitTransfer transfer = GitTransfer.Push)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var paths = remote == null
            ? await resolve(cancellationToken).ConfigureAwait(false)
            : await GitRemoteDestination.ResolveAsync(
                resolve, remote, transfer, _operations.ReadTransferConfigAsync, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        await _operations.ExecuteRequiredBufferedAsync(
            operationName,
            arguments,
            paths.WorkTreeDirectory,
            recoveryHint,
            cancellationToken).ConfigureAwait(false);
    }

    private static string NormalizeBranchName(string branchName)
    {
        var normalized = branchName.Trim();
        return GitBranchNameValidator.IsValidBranchName(normalized)
            ? normalized
            : throw new ArgumentException("Branch name is not valid.", nameof(branchName));
    }

    private static string NormalizeStartPoint(string startPoint)
    {
        var normalized = startPoint.Trim();
        if (normalized.Equals("HEAD", StringComparison.Ordinal) ||
            (normalized.Length is 40 or 64 && normalized.All(Uri.IsHexDigit)))
        {
            return normalized;
        }

        return "refs/heads/" + NormalizeBranchName(normalized);
    }

    private static string NormalizeTagName(string tagName)
    {
        var normalized = tagName.Trim();
        return GitTagNameValidator.IsValidTagName(normalized)
            ? normalized
            : throw new ArgumentException("Tag name is not valid.", nameof(tagName));
    }
}
