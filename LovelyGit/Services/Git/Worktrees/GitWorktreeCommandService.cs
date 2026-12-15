using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Worktrees;

namespace ExpressThat.LovelyGit.Services.Git.Worktrees;

internal sealed partial class GitWorktreeCommandService
{
    private readonly GitOperationService _operations;

    public GitWorktreeCommandService(GitOperationService operations)
    {
        _operations = operations;
    }

    public async Task LockAsync(
        ResolveSavedCheckout resolve,
        string worktreePath,
        string? reason,
        CancellationToken cancellationToken) =>
        await MutateExistingAsync(
            resolve,
            worktreePath,
            "Lock worktree",
            target => string.IsNullOrWhiteSpace(reason)
                ? ["worktree", "lock", "--", target]
                : ["worktree", "lock", "--reason", reason.Trim(), "--", target],
            "Unlock the worktree before trying to lock it again.",
            cancellationToken).ConfigureAwait(false);

    public async Task UnlockAsync(
        ResolveSavedCheckout resolve,
        string worktreePath,
        CancellationToken cancellationToken) =>
        await MutateExistingAsync(
            resolve,
            worktreePath,
            "Unlock worktree",
            target => ["worktree", "unlock", "--", target],
            "The worktree may already be unlocked or may no longer exist.",
            cancellationToken).ConfigureAwait(false);

    public async Task<string> RemoveAsync(
        ResolveSavedCheckout resolve,
        string worktreePath,
        string? expectedHead,
        bool force,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(expectedHead) || !Path.IsPathFullyQualified(worktreePath))
        {
            throw new InvalidOperationException("Refresh the worktree list and review the checkout before removal.");
        }

        var paths = await resolve(cancellationToken).ConfigureAwait(false);
        var worktree = await FindExistingAsync(paths, worktreePath, allowCurrent: false, cancellationToken);
        var target = worktree.Path;
        if (worktree.IsLocked)
        {
            throw new InvalidOperationException("Unlock the worktree before removing it.");
        }
        if (!PathsEqual(target, worktreePath) || worktree.Head != expectedHead ||
            (worktree.BranchName == null && !IsDetachedHead(worktree.Head)))
        {
            throw new InvalidOperationException("The worktree HEAD changed. Refresh and review the checkout again.");
        }
        await resolve.RecheckAsync(paths, cancellationToken).ConfigureAwait(false);
        await ValidateLinkAsync(paths, worktree, cancellationToken).ConfigureAwait(false);
        RequireRegistration(worktree, cancellationToken);
        if (GitWorktreeMetadata.ReadHead(worktree.AdminDirectory, false, cancellationToken) != expectedHead ||
            GitWorktreeMetadata.ReadLock(worktree.AdminDirectory, cancellationToken) != null)
            throw new InvalidOperationException("The worktree HEAD or lock changed. Refresh and review the checkout again.");

        await _operations.ExecuteRequiredBufferedAsync(
            "Remove worktree",
            force
                ? ["worktree", "remove", "--force", "--", target]
                : ["worktree", "remove", "--", target],
            paths.WorkTreeDirectory,
            force
                ? "Unlock the worktree and close programs using its files, then try again."
                : "Commit or discard changes in the worktree, or explicitly choose force removal.",
            cancellationToken).ConfigureAwait(false);
        return target;
    }

    private static async Task ValidateLinkAsync(
        GitRepositoryPaths paths,
        GitWorktree worktree,
        CancellationToken cancellationToken)
    {
        var target = worktree.Path;
        // A stale worktrees/<name>/gitdir can point at a folder that has been
        // replaced by a different checkout. Check the reverse pointer too.
        if (!File.Exists(Path.Combine(target, ".git")))
        {
            throw new InvalidOperationException("The linked worktree is missing or was replaced. Check the folder.");
        }
        var linked = await GitRepositoryDiscovery.ResolveRepositoryPathsAsync(target, cancellationToken);
        if (!PathsEqual(linked.WorktreeGitDirectory, worktree.AdminDirectory) ||
            !PathsEqual(linked.GitDirectory, paths.GitDirectory))
        {
            throw new InvalidOperationException("The folder no longer points to this linked worktree. Refresh the list.");
        }
    }

    private static bool IsDetachedHead(string value) =>
        value.Length is 40 or 64 && value.All(char.IsAsciiHexDigit);

    public async Task<string> ValidateExistingAsync(
        GitRepositoryPaths paths,
        string worktreePath,
        bool allowCurrent,
        CancellationToken cancellationToken) =>
        (await FindExistingAsync(paths, worktreePath, allowCurrent, cancellationToken)).Path;

    private static async Task<GitWorktree> FindExistingAsync(
        GitRepositoryPaths paths,
        string worktreePath,
        bool allowCurrent,
        CancellationToken cancellationToken)
    {
        var target = NormalizePath(worktreePath);
        var worktree = await GitWorktreeReader.FindAsync(paths, target, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException("The selected worktree no longer exists.");
        if (worktree.UnavailableReason is { } reason)
            throw new InvalidOperationException(reason);
        if (!allowCurrent && worktree.IsCurrent)
        {
            throw new InvalidOperationException("The current worktree cannot be changed from this action.");
        }

        if (!allowCurrent && worktree.IsMain)
        {
            throw new InvalidOperationException("The main worktree cannot be locked, unlocked or removed.");
        }

        // Open, Reveal and Terminal must never follow a stale link to another repository.
        // Git can still lock or unlock the metadata of a disconnected portable checkout.
        if (allowCurrent && !worktree.IsCurrent && !worktree.IsMain)
            await ValidateLinkAsync(paths, worktree, cancellationToken).ConfigureAwait(false);
        return worktree;
    }

    private async Task MutateExistingAsync(
        ResolveSavedCheckout resolve,
        string worktreePath,
        string operationName,
        Func<string, IReadOnlyList<string>> createArguments,
        string recoveryHint,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var paths = await resolve(cancellationToken).ConfigureAwait(false);
        var worktree = await FindExistingAsync(paths, worktreePath, allowCurrent: false, cancellationToken)
            .ConfigureAwait(false);
        await resolve.RecheckAsync(paths, cancellationToken).ConfigureAwait(false);
        RequireRegistration(worktree, cancellationToken);
        await _operations.ExecuteRequiredBufferedAsync(
            operationName,
            createArguments(worktree.Path),
            paths.WorkTreeDirectory,
            recoveryHint,
            cancellationToken).ConfigureAwait(false);
        await resolve.RecheckAfterGitAsync(paths).ConfigureAwait(false);
    }

    private static void RequireRegistration(GitWorktree worktree, CancellationToken token)
    {
        var backlink = GitWorktreeMetadata.ReadBacklink(worktree.AdminDirectory, token);
        if (backlink == null || !PathsEqual(backlink, worktree.Path))
            throw new InvalidOperationException("The worktree registration changed. Refresh and review the folder again.");
    }

    internal static string NormalizePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path.Trim()))
        {
            throw new ArgumentException("Choose an absolute path for the worktree.", nameof(path));
        }

        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(path.Trim()));
    }

    private static bool PathsEqual(string left, string right) =>
        string.Equals(
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(left)),
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(right)),
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
}
