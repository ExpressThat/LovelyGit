using ExpressThat.LovelyGit.Services.Git.Branches;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Refs;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Worktrees;

namespace ExpressThat.LovelyGit.Services.Git.Worktrees;

internal sealed partial class GitWorktreeCommandService
{
    private const string WorktreeCheckoutWorkerCount = "checkout.workers=8";

    public async Task CreateAsync(
        ResolveSavedCheckout resolve,
        string worktreePath,
        string branchName,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var destination = NormalizePath(worktreePath);
        if (!GitBranchNameValidator.IsValidBranchName(branchName))
            throw new ArgumentException("Branch name is not valid.", nameof(branchName));
        var branch = branchName.Trim();
        var paths = await resolve(cancellationToken).ConfigureAwait(false);
        var anchor = CheckDestination(paths, destination);
        var existing = await GitWorktreeReader.FindAsync(paths, destination, cancellationToken).ConfigureAwait(false);
        if (existing != null)
            throw new InvalidOperationException("This folder is already a repository worktree.");

        var format = await GitRepositoryDiscovery.ReadObjectFormatAsync(paths.GitDirectory, cancellationToken)
            .ConfigureAwait(false);
        await resolve.RecheckAsync(paths, cancellationToken).ConfigureAwait(false);
        if (CheckDestination(paths, destination) != anchor)
            throw new InvalidOperationException("The worktree destination changed. Review the folder before trying again.");

        // Git also accepts a tag, revision expression or inferred remote branch.
        // The worktree picker only offers existing local branches.
        var reference = $"refs/heads/{branch}";
        var tip = await GitHeadReader.ResolveRefAsync(paths.GitDirectory, reference, format, cancellationToken)
            .ConfigureAwait(false);
        if (!tip.HasValue)
            throw new InvalidOperationException("The local branch is missing or unreadable. Refresh and select it again.");

        await _operations.ExecuteRequiredBufferedAsync(
            "Create worktree",
            CreateArguments(destination, branch),
            paths.WorkTreeDirectory,
            "Choose an empty folder and a local branch that is not checked out in another worktree.",
            cancellationToken).ConfigureAwait(false);
        await resolve.RecheckAfterGitAsync(paths).ConfigureAwait(false);
        await VerifyCreatedAsync(paths, destination, reference).ConfigureAwait(false);
    }

    internal static IReadOnlyList<string> CreateArguments(string destination, string branch) =>
        ["-c", WorktreeCheckoutWorkerCount, "worktree", "add", "--", destination, branch];

    // Git can create missing intermediate folders. Pin the nearest existing
    // directory so a new drive, mount or replacement folder cannot take its place.
    private static (string Path, DirectoryIdentity Identity) CheckDestination(
        GitRepositoryPaths paths, string destination)
    {
        var target = new DirectoryInfo(destination);
        RejectMetadata(paths, target);
        if (File.Exists(destination))
            throw new InvalidOperationException("There is already a file at the worktree destination.");
        if (target.Exists && target.EnumerateFileSystemInfos().Any())
            throw new InvalidOperationException("The worktree destination must be empty.");

        var anchor = target;
        while (anchor != null && !anchor.Exists)
        {
            if (File.Exists(anchor.FullName))
                throw new InvalidOperationException("A file blocks the worktree destination.");
            anchor = anchor.Parent;
        }
        if (anchor == null || DirectoryIdentity.Read(anchor.FullName) is not { } identity)
            throw new InvalidOperationException("Could not verify the worktree destination. Check the folder and drive.");

        for (var folder = anchor; folder != null; folder = folder.Parent)
        {
            if ((folder.Attributes & FileAttributes.ReparsePoint) != 0 &&
                folder.ResolveLinkTarget(returnFinalTarget: true) is DirectoryInfo physical)
                RejectMetadata(paths, physical);
        }
        return (anchor.FullName, identity);
    }

    private static void RejectMetadata(GitRepositoryPaths paths, DirectoryInfo target)
    {
        for (var folder = target; folder != null; folder = folder.Parent)
        {
            if (folder.Name.Equals(".git", PrimaryWorktreePath.PathComparison) ||
                folder.FullName.Equals(paths.GitDirectory, PrimaryWorktreePath.PathComparison) ||
                folder.FullName.Equals(paths.WorktreeGitDirectory, PrimaryWorktreePath.PathComparison))
                throw new InvalidOperationException("Choose a destination outside Git metadata folders.");
        }
    }

    private static async Task VerifyCreatedAsync(GitRepositoryPaths source, string destination, string reference)
    {
        try
        {
            var created = await GitRepositoryDiscovery.ResolveRepositoryPathsAsync(destination, default)
                .ConfigureAwait(false);
            if (PathsEqual(created.GitDirectory, source.GitDirectory) &&
                PathsEqual(created.WorkTreeDirectory, destination) &&
                GitWorktreeMetadata.ReadBacklink(created.WorktreeGitDirectory, default) is { } backlink &&
                PathsEqual(backlink, destination) &&
                GitWorktreeMetadata.ReadHead(created.WorktreeGitDirectory, true, default) == $"ref: {reference}")
                return;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException
            or ArgumentException or InvalidDataException or NotSupportedException)
        {
            throw new InvalidOperationException(CreatedButUnverified, error);
        }
        throw new InvalidOperationException(CreatedButUnverified);
    }

    private const string CreatedButUnverified =
        "Git created the worktree, but its branch or link could not be verified. Check the folder before retrying.";
}
