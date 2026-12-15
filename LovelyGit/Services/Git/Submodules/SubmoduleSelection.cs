using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;

namespace ExpressThat.LovelyGit.Services.Git.Submodules;

// Git accepts directory prefixes and pathspecs. A row in the submodule panel
// authorizes exactly one declared gitlink, even when the path contains brackets.
internal sealed record SubmoduleSelection(
    GitSubmoduleDefinition Definition,
    GitObjectId Commit,
    string Folder,
    DirectoryIdentity? Identity)
{
    internal static string Normalize(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || path.Contains(':') || path.EndsWith('/') || path.EndsWith('\\'))
            throw new ArgumentException("Select one repository-relative submodule path.", nameof(path));
        try
        {
            return GitPathspecs.NormalizeFile(path);
        }
        catch (InvalidOperationException error)
        {
            throw new ArgumentException("The submodule path is invalid or escapes the repository.", nameof(path), error);
        }
    }

    internal static string ResolveFolder(string root, string relative)
    {
        var folder = root;
        foreach (var segment in relative.Split('/'))
        {
            if (OperatingSystem.IsWindows() && (segment.EndsWith('.') || segment.EndsWith(' ')))
                throw new ArgumentException("Select an unambiguous submodule path.", nameof(relative));
            folder = Path.Combine(folder, segment);
            RejectLink(folder);
        }
        return folder;
    }

    internal static void RejectLink(string path)
    {
        if (Path.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new InvalidOperationException("A symbolic link or junction blocks the submodule path.");
    }

    internal static async Task<SubmoduleSelection> ReadAsync(
        GitRepositoryPaths paths, string path, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        RejectLink(Path.Combine(paths.WorkTreeDirectory, ".gitmodules"));
        var definitions = await GitModulesReader.ReadAsync(paths.WorkTreeDirectory, token).ConfigureAwait(false);
        GitSubmoduleDefinition? selected = null;
        foreach (var definition in definitions)
        {
            if (definition.Path != path) continue;
            if (selected != null)
                throw new InvalidOperationException("Multiple submodules use this path. Check .gitmodules.");
            selected = definition;
        }
        if (selected == null)
            throw new ArgumentException("Select one exact submodule path from .gitmodules.", nameof(path));
        if (definitions.Any(item => item.Name == selected.Name && item.Path != path))
            throw new InvalidOperationException("Multiple submodules use this name. Check .gitmodules.");

        var folder = ResolveFolder(paths.WorkTreeDirectory, path);
        RejectLink(Path.Combine(folder, ".git"));
        var format = await GitRepositoryDiscovery.ReadObjectFormatAsync(paths.GitDirectory, token).ConfigureAwait(false);
        var entries = await new GitIndexReader().ReadEntriesForPathAsync(
            paths.WorktreeGitDirectory, format, path, token).ConfigureAwait(false);
        if (entries is not [{ Mode: "160000", Stage: 0 } entry])
            throw new InvalidOperationException("The selected submodule is missing or conflicted in the index. Refresh it.");

        DirectoryIdentity? identity = null;
        if (Directory.Exists(folder))
            identity = DirectoryIdentity.Read(folder)
                ?? throw new InvalidOperationException("Could not verify the submodule folder.");
        return new SubmoduleSelection(selected, entry.ObjectId, folder, identity);
    }
}
