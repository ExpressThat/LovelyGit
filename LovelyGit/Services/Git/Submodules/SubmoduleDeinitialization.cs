using System.Buffers.Binary;
using CliWrap;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Refs;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Worktrees;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;

namespace ExpressThat.LovelyGit.Services.Git.Submodules;

internal readonly record struct SubmoduleDeinitialization(string Admin, DirectoryIdentity Identity)
{
    internal static async Task<SubmoduleDeinitialization> VerifyAsync(
        GitRepositoryPaths parent, SubmoduleSelection selected, string? expectedReviewId, CancellationToken token)
    {
        var folder = SubmoduleSelection.ResolveFolder(parent.WorkTreeDirectory, selected.Definition.Path);
        SubmoduleSelection.RejectLink(Path.Combine(folder, ".git"));
        if (selected.Identity != DirectoryIdentity.Read(folder))
            throw new InvalidOperationException("The submodule folder changed. Review it again.");
        if (selected.Identity == null || !File.Exists(Path.Combine(folder, ".git")))
            throw new InvalidOperationException("Check the submodule folder and its .git link before deinitializing.");
        var child = await GitRepositoryDiscovery.ResolveRepositoryPathsAsync(folder, token).ConfigureAwait(false);
        var name = SubmoduleSelection.Normalize(selected.Definition.Name);
        var expected = SubmoduleSelection.ResolveFolder(parent.WorktreeGitDirectory, $"modules/{name}");
        var comparison = PrimaryWorktreePath.PathComparison;
        if (!expected.Equals(child.WorktreeGitDirectory, comparison) ||
            !expected.Equals(child.GitDirectory, comparison) ||
            !folder.Equals(child.WorkTreeDirectory, comparison) ||
            DirectoryIdentity.Read(expected) is not { } identity)
            throw new InvalidOperationException("The checkout no longer points to this submodule. Check the .git link.");

        var format = selected.Commit.ObjectFormat;
        var head = await GitHeadReader.ReadAsync(expected, expected, format, token).ConfigureAwait(false);
        if (head.Target != selected.Commit)
            throw new InvalidOperationException(
                "The submodule has a different commit. Save local work and check the recorded commit first.");
        var review = SubmoduleReview.Create(selected.Definition, selected.Identity.Value, identity, head);
        if (review != expectedReviewId)
            throw new InvalidOperationException(
                "The submodule changed. Refresh the list and review the checkout before deinitializing.");
        return new SubmoduleDeinitialization(expected, identity);
    }

    internal async Task RequireCleanAsync(
        GitCliService git, SubmoduleSelection selected, CancellationToken token)
    {
        var requiresGit = GitIndexReader.ScanPaths(
            Admin, selected.Commit.ObjectFormat, CheckEntry, token, checkExtensions: true);
        if (requiresGit || !File.Exists(Path.Combine(Admin, "index")))
            throw new InvalidOperationException("Cannot verify local changes with this submodule index.");

        // Parent status can hide changes via submodule.<name>.ignore. Inspect the child
        // directly and include ignored files, which deinit can remove even without force.
        var dirty = false;
        var result = await git.CreateCommand(
            [
                "--no-optional-locks", "--git-dir", Admin, "--work-tree", selected.Folder,
                "-c", "core.fsmonitor=false", "-c", "core.untrackedCache=false",
                "status", "--porcelain=v1", "-z", "--untracked-files=normal",
                "--ignored=matching", "--ignore-submodules=none",
            ], selected.Folder, validateExitCode: false)
            .WithStandardOutputPipe(PipeTarget.Create(async (stream, ct) =>
            {
                var buffer = new byte[4096];
                while (await stream.ReadAsync(buffer, ct).ConfigureAwait(false) > 0)
                    dirty = true;
            }))
            .ExecuteAsync(token).ConfigureAwait(false);
        if (result.ExitCode != 0)
            throw new InvalidOperationException("Git could not verify local changes. Check the submodule before retrying.");
        if (dirty)
            throw new InvalidOperationException(
                "The submodule contains local changes, untracked or ignored files. Save or move them before deinitializing.");

        bool CheckEntry(ReadOnlySpan<byte> name, ReadOnlySpan<byte> entry, ushort flags, ushort extended)
        {
            // Status can omit edited files with assume-unchanged or skip-worktree set.
            if ((flags & 0x8000) != 0 || (extended & 0x4000) != 0)
                throw new InvalidOperationException(
                    "Git may hide local changes in this submodule. Review assume-unchanged or skip-worktree flags first.");
            if (BinaryPrimitives.ReadUInt32BigEndian(entry[24..]) == 0xe000)
            {
                var relative = SubmoduleSelection.Normalize(System.Text.Encoding.UTF8.GetString(name));
                var nested = SubmoduleSelection.ResolveFolder(selected.Folder, relative);
                if (Directory.Exists(nested) && Directory.EnumerateFileSystemEntries(nested).Any())
                    throw new InvalidOperationException(
                        "Check local files and deinitialize the nested submodule first.");
            }
            return true;
        }
    }
}
