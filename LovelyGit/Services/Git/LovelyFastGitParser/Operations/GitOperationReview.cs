using System.Security.Cryptography;
using System.Text;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Refs;

namespace ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Operations;

internal readonly record struct GitOperationReview(GitRepositoryOperationKind Kind, string Id)
{
    public static async Task<GitOperationReview?> ReadAsync(string path, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var paths = await GitRepositoryDiscovery.ResolveRepositoryPathsAsync(path, cancellationToken)
            .ConfigureAwait(false);
        return await ReadAsync(paths, cancellationToken).ConfigureAwait(false);
    }

    public static async Task<GitOperationReview?> ReadAsync(GitRepositoryPaths paths, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var directory = paths.WorktreeGitDirectory;
        if (GitRepositoryOperationStateReader.Read(directory) is not { } kind) return null;

        var format = await GitRepositoryDiscovery.ReadObjectFormatAsync(paths.GitDirectory, cancellationToken)
            .ConfigureAwait(false);
        var head = await GitHeadReader.ReadAsync(directory, paths.GitDirectory, format, cancellationToken)
            .ConfigureAwait(false);
        if (head.Target == null)
            throw new InvalidOperationException("Cannot verify the current commit. Check HEAD before continuing.");

        // A second merge can start on the same branch while a confirmation is open.
        // Use the worktree's own markers, including the current step of a rebase.
        using var identity = new MemoryStream();
        using var writer = new BinaryWriter(identity, Encoding.UTF8, leaveOpen: true);
        writer.Write(paths.WorkTreeDirectory);
        writer.Write(directory);
        writer.Write(paths.GitDirectory);
        writer.Write((int)kind);
        writer.Write(head.BranchName ?? string.Empty);
        writer.Write(head.Target.Value.Value);
        switch (kind)
        {
            case GitRepositoryOperationKind.Merge:
                AddMarker("MERGE_HEAD");
                break;
            case GitRepositoryOperationKind.CherryPick:
                AddMarker("CHERRY_PICK_HEAD");
                break;
            case GitRepositoryOperationKind.Revert:
                AddMarker("REVERT_HEAD");
                break;
            case GitRepositoryOperationKind.Rebase:
                var root = Directory.Exists(Path.Combine(directory, "rebase-merge"))
                    ? "rebase-merge"
                    : "rebase-apply";
                writer.Write(root);
                writer.Write(Directory.GetCreationTimeUtc(Path.Combine(directory, root)).Ticks);
                foreach (var file in RebaseMarkers)
                {
                    var marker = Path.Combine(root, file);
                    if (File.Exists(Path.Combine(directory, marker))) AddMarker(marker);
                }
                break;
            default:
                throw new InvalidOperationException("Unsupported repository operation.");
        }
        writer.Flush();
        var id = SHA256.HashData(identity.GetBuffer().AsSpan(0, (int)identity.Length));
        return new GitOperationReview(kind, Convert.ToHexString(id));

        void AddMarker(string name)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var file = Path.Combine(directory, name);
            using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            writer.Write(name);
            writer.Write(File.GetLastWriteTimeUtc(stream.SafeFileHandle).Ticks);
            writer.Write(SHA256.HashData(stream));
        }
    }

    public static async Task RequireCurrentAsync(
        GitRepositoryPaths paths, GitRepositoryOperationKind kind, string? expectedId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(expectedId))
            throw new InvalidOperationException("Refresh and review the current operation before proceeding.");
        var current = await ReadAsync(paths, cancellationToken).ConfigureAwait(false);
        if (current is null || current.Value.Kind != kind || current.Value.Id != expectedId)
            throw new InvalidOperationException("The operation changed. Refresh and review the current operation.");
    }

    private static readonly string[] RebaseMarkers =
        ["head-name", "orig-head", "onto", "msgnum", "next", "stopped-sha", "original-commit"];
}
