using ExpressThat.LovelyGit.Services.Git.Cli;

namespace LovelyGit.Tests.Git.Stashes;

internal static class StashHistoryFixture
{
    internal static readonly RepositoryTemplate<(string Original, string Newest)> History =
        new("lovelygit-stash-review-", Initialize);

    internal static string[] Snapshot(string root)
    {
        var git = Path.Combine(root, ".git");
        return [
            File.ReadAllText(Path.Combine(git, "HEAD")),
            File.ReadAllText(Path.Combine(git, "logs", "refs", "stash")),
            File.ReadAllText(Path.Combine(git, "refs", "stash")),
            File.ReadAllText(Path.Combine(root, "tracked.txt")),
            File.Exists(Path.Combine(git, "refs", "heads", "recovered")).ToString(),
            Convert.ToHexString(File.ReadAllBytes(Path.Combine(git, "index"))),
        ];
    }

    private static (string, string) Initialize(DirectoryInfo directory)
    {
        var root = directory.FullName;
        InitializedRepositoryTemplate.CopyInto(directory);
        var git = new GitCliService();
        var file = Path.Combine(root, "tracked.txt");
        File.WriteAllText(file, "base");
        git.ExecuteBufferedAsync(["add", "tracked.txt"], root).GetAwaiter().GetResult();
        git.ExecuteBufferedAsync(["commit", "-m", "Base"], root).GetAwaiter().GetResult();
        return (Save("original"), Save("newer"));

        string Save(string text)
        {
            File.WriteAllText(file, text);
            git.ExecuteBufferedAsync(["stash", "push", "-m", text], root).GetAwaiter().GetResult();
            return File.ReadAllText(Path.Combine(root, ".git", "refs", "stash")).Trim();
        }
    }
}
