using ExpressThat.LovelyGit.Services.Git.Cli;

namespace LovelyGit.Tests.Git.Submodules;

internal static class SubmoduleRepositoryTemplate
{
    private static readonly RepositoryTemplate<string> Template = new(
        "lovelygit-submodules-template-",
        Initialize);

    public static DirectoryInfo CreateCopy(string prefix) => Template.CreateCopy(prefix).Directory;

    internal static async Task<string> ReviewAsync(string parent)
    {
        var reader = new ExpressThat.LovelyGit.Services.Git.Submodules.NativeSubmoduleReader();
        var review = Assert.Single(await reader.ReadAsync(parent, default)).ReviewId;
        return Assert.IsType<string>(review);
    }

    private static string Initialize(DirectoryInfo root)
    {
        var childPath = Path.Combine(root.FullName, "child");
        var parentPath = Path.Combine(root.FullName, "parent");
        Directory.CreateDirectory(childPath);
        Directory.CreateDirectory(parentPath);
        var childBase = InitializeRepository(childPath);
        var childHead = GitFastImportSnapshotSeeder.SeedCommitAsync(
                childPath,
                "refs/heads/master",
                childBase,
                "Library",
                [new GitTestFile("library.txt", "library\n")])
            .GetAwaiter().GetResult();
        RunGit(childPath, ["reset", "--hard"]);
        var parentBase = InitializeRepository(parentPath);
        // A relative sibling URL keeps .gitmodules identical to the committed blob in each copy.
        const string childUrl = "../child";
        var definition =
            $"[submodule \"library\"]\n\tpath = deps/library\n\turl = {childUrl}\n";
        GitFastImportSnapshotSeeder.SeedCommitAsync(
                parentPath,
                "refs/heads/master",
                parentBase,
                "Add submodule",
                [new GitTestFile(".gitmodules", definition)],
                [new GitTestGitlink("deps/library", childHead)])
            .GetAwaiter().GetResult();
        RunGit(parentPath, ["reset", "--hard"]);
        var worktree = Directory.CreateDirectory(Path.Combine(parentPath, "deps", "library"));
        // Both links stay inside each disposable copy. No shell setup or per-copy
        // rewrites of .gitmodules, configuration, or gitdir pointers are needed.
        var admin = Directory.CreateDirectory(Path.Combine(parentPath, ".git", "modules", "library"));
        CopyDirectory(new DirectoryInfo(Path.Combine(childPath, ".git")), admin);
        File.Copy(Path.Combine(childPath, "library.txt"), Path.Combine(worktree.FullName, "library.txt"));
        File.WriteAllText(Path.Combine(worktree.FullName, ".git"), "gitdir: ../../.git/modules/library\n");
        File.AppendAllText(Path.Combine(admin.FullName, "config"), "\n[core]\n\tworktree = ../../../deps/library\n");
        return childHead;
    }

    private static string InitializeRepository(string path)
    {
        var head = InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(path), "master");
        File.AppendAllText(
            Path.Combine(path, ".git", "config"),
            "\n[protocol \"file\"]\n\tallow = always\n");
        return head;
    }

    private static void CopyDirectory(DirectoryInfo source, DirectoryInfo destination)
    {
        foreach (var directory in source.EnumerateDirectories("*", SearchOption.AllDirectories))
            Directory.CreateDirectory(Path.Combine(destination.FullName,
                Path.GetRelativePath(source.FullName, directory.FullName)));
        foreach (var file in source.EnumerateFiles("*", SearchOption.AllDirectories))
            file.CopyTo(Path.Combine(destination.FullName,
                Path.GetRelativePath(source.FullName, file.FullName)));
    }

    private static void RunGit(string path, IReadOnlyList<string> arguments) =>
        new GitCliService().ExecuteBufferedAsync(arguments, path).GetAwaiter().GetResult();
}
