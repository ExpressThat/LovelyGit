using ExpressThat.LovelyGit.Services.Git.Cli;

namespace LovelyGit.Tests.Git;

internal static class InitializedRepositoryTemplate
{
    private static readonly RepositoryTemplate<string> Main = new(
        "lovelygit-main-base-template-",
        directory => Initialize(directory, "main"));
    private static readonly RepositoryTemplate<string> Master = new(
        "lovelygit-master-base-template-",
        directory => Initialize(directory, "master"));

    public static string CopyInto(DirectoryInfo directory, string branchName = "main")
    {
        var template = branchName.Equals("master", StringComparison.Ordinal)
            ? Master
            : Main;
        return template.CopyInto(directory);
    }

    private static string Initialize(DirectoryInfo directory, string branchName)
    {
        var git = new GitCliService();
        Run(git, directory, ["init", "--initial-branch", branchName]);
        File.AppendAllText(
            Path.Combine(directory.FullName, ".git", "config"),
            "\n[user]\n\tname = LovelyGit Test\n\temail = test@example.invalid\n" +
            "[core]\n\tautocrlf = false\n");
        Run(git, directory, ["commit", "--allow-empty", "-m", "Initial"]);
        return File.ReadAllText(Path.Combine(
            directory.FullName,
            ".git",
            "refs",
            "heads",
            branchName)).Trim();
    }

    private static void Run(
        GitCliService git,
        DirectoryInfo directory,
        IReadOnlyList<string> arguments) =>
        git.ExecuteBufferedAsync(arguments, directory.FullName)
            .GetAwaiter().GetResult();
}
