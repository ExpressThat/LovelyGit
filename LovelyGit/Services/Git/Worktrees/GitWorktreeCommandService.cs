using ExpressThat.LovelyGit.Services.Git.Branches;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Worktrees;

namespace ExpressThat.LovelyGit.Services.Git.Worktrees;

internal sealed class GitWorktreeCommandService
{
    private const string WorktreeCheckoutWorkerCount = "checkout.workers=8";
    private readonly GitOperationService _operations;

    public GitWorktreeCommandService(GitOperationService operations)
    {
        _operations = operations;
    }

    public async Task CreateAsync(
        string repositoryPath,
        string worktreePath,
        string branchName,
        CancellationToken cancellationToken)
    {
        var paths = await GitRepositoryDiscovery
            .ResolveRepositoryPathsAsync(repositoryPath, cancellationToken)
            .ConfigureAwait(false);
        var destination = NormalizePath(worktreePath);
        var branch = branchName.Trim();
        if (!GitBranchNameValidator.IsValidBranchName(branch))
        {
            throw new ArgumentException("Branch name is not valid.", nameof(branchName));
        }

        if (Directory.Exists(destination) && Directory.EnumerateFileSystemEntries(destination).Any())
        {
            throw new InvalidOperationException("The worktree destination must be empty.");
        }

        var existing = await GitWorktreeReader
            .ReadAsync(paths, cancellationToken)
            .ConfigureAwait(false);
        if (existing.Any(worktree => PathsEqual(worktree.Path, destination)))
        {
            throw new InvalidOperationException("This folder is already a repository worktree.");
        }

        await _operations.ExecuteRequiredBufferedAsync(
            "Create worktree",
            CreateArguments(destination, branch),
            paths.WorkTreeDirectory,
            "Choose an empty folder and a local branch that is not checked out in another worktree.",
            cancellationToken).ConfigureAwait(false);
    }

    internal static IReadOnlyList<string> CreateArguments(string destination, string branch) =>
        ["-c", WorktreeCheckoutWorkerCount, "worktree", "add", "--", destination, branch];

    public async Task LockAsync(
        string repositoryPath,
        string worktreePath,
        string? reason,
        CancellationToken cancellationToken) =>
        await MutateExistingAsync(
            repositoryPath,
            worktreePath,
            "Lock worktree",
            target => string.IsNullOrWhiteSpace(reason)
                ? ["worktree", "lock", "--", target]
                : ["worktree", "lock", "--reason", reason.Trim(), "--", target],
            "Unlock the worktree before trying to lock it again.",
            allowCurrent: false,
            cancellationToken).ConfigureAwait(false);

    public async Task UnlockAsync(
        string repositoryPath,
        string worktreePath,
        CancellationToken cancellationToken) =>
        await MutateExistingAsync(
            repositoryPath,
            worktreePath,
            "Unlock worktree",
            target => ["worktree", "unlock", "--", target],
            "The worktree may already be unlocked or may no longer exist.",
            allowCurrent: false,
            cancellationToken).ConfigureAwait(false);

    public async Task<string> RemoveAsync(
        string repositoryPath,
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

        var paths = await GitRepositoryDiscovery.ResolveRepositoryPathsAsync(repositoryPath, cancellationToken);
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
        await ValidateLinkAsync(paths, worktree, cancellationToken).ConfigureAwait(false);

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
        string repositoryPath,
        string worktreePath,
        bool allowCurrent,
        CancellationToken cancellationToken)
    {
        var paths = await GitRepositoryDiscovery
            .ResolveRepositoryPathsAsync(repositoryPath, cancellationToken)
            .ConfigureAwait(false);
        return await ValidateExistingAsync(paths, worktreePath, allowCurrent, cancellationToken)
            .ConfigureAwait(false);
    }

    private static async Task<string> ValidateExistingAsync(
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
        var worktrees = await GitWorktreeReader
            .ReadAsync(paths, cancellationToken)
            .ConfigureAwait(false);
        var worktree = worktrees.FirstOrDefault(candidate => PathsEqual(candidate.Path, target))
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

    private async Task<string> MutateExistingAsync(
        string repositoryPath,
        string worktreePath,
        string operationName,
        Func<string, IReadOnlyList<string>> createArguments,
        string recoveryHint,
        bool allowCurrent,
        CancellationToken cancellationToken)
    {
        var paths = await GitRepositoryDiscovery
            .ResolveRepositoryPathsAsync(repositoryPath, cancellationToken)
            .ConfigureAwait(false);
        var target = await ValidateExistingAsync(
            paths, worktreePath, allowCurrent, cancellationToken).ConfigureAwait(false);
        await _operations.ExecuteRequiredBufferedAsync(
            operationName,
            createArguments(target),
            paths.WorkTreeDirectory,
            recoveryHint,
            cancellationToken).ConfigureAwait(false);
        return target;
    }

    private static string NormalizePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new ArgumentException("Worktree path is required.", nameof(path));
        }

        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(path.Trim()));
    }

    private static bool PathsEqual(string left, string right) =>
        string.Equals(
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(left)),
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(right)),
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
}
