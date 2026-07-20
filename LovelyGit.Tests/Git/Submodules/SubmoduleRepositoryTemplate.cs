using ExpressThat.LovelyGit.Services.Git.Cli;

namespace LovelyGit.Tests.Git.Submodules;

internal static class SubmoduleRepositoryTemplate
{
    private static readonly RepositoryTemplate<string> Template = new(
        "lovelygit-submodules-template-",
        Initialize);

    public static DirectoryInfo CreateCopy(string prefix)
    {
        var (root, templateRoot) = Template.CreateCopy(prefix);
        RewriteCopiedPaths(root, templateRoot);
        return root;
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
        var childUrl = childPath.Replace('\\', '/');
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
        CopyDirectory(new DirectoryInfo(childPath), worktree);
        RunGit(parentPath, ["submodule", "absorbgitdirs", "--", "deps/library"]);
        return root.FullName;
    }

    private static string InitializeRepository(string path)
    {
        var head = InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(path), "master");
        File.AppendAllText(
            Path.Combine(path, ".git", "config"),
            "\n[protocol \"file\"]\n\tallow = always\n");
        return head;
    }

    private static void RewriteCopiedPaths(DirectoryInfo root, string templateRoot)
    {
        foreach (var path in RewrittenPaths(root))
        {
            if (!File.Exists(path)) continue;
            var content = File.ReadAllText(path);
            var attributes = File.GetAttributes(path);
            var rewritten = content
                .Replace(templateRoot, root.FullName, StringComparison.OrdinalIgnoreCase)
                .Replace(
                    templateRoot.Replace('\\', '/'),
                    root.FullName.Replace('\\', '/'),
                    StringComparison.OrdinalIgnoreCase)
                .Replace(
                    templateRoot.Replace("\\", "\\\\", StringComparison.Ordinal),
                    root.FullName.Replace("\\", "\\\\", StringComparison.Ordinal),
                    StringComparison.OrdinalIgnoreCase);
            File.SetAttributes(path, FileAttributes.Normal);
            File.WriteAllText(path, rewritten);
            File.SetAttributes(path, attributes);
        }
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

    private static IEnumerable<string> RewrittenPaths(DirectoryInfo root)
    {
        var parent = Path.Combine(root.FullName, "parent");
        yield return Path.Combine(parent, ".gitmodules");
        yield return Path.Combine(parent, ".git", "config");
        yield return Path.Combine(parent, ".git", "modules", "deps", "library", "config");
        yield return Path.Combine(parent, "deps", "library", ".git");
    }

    private static void RunGit(string path, IReadOnlyList<string> arguments) =>
        new GitCliService().ExecuteBufferedAsync(arguments, path).GetAwaiter().GetResult();
}
