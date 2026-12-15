using ExpressThat.LovelyGit.Services.Git.Cli;
using LovelyGit.Tests.Git.Branches;

namespace LovelyGit.Tests.Git.Rebase;

internal static class InteractiveRebaseFixture
{
    private static readonly RepositoryTemplate<History> Independent = new(
        "lovelygit-reorder-template-",
        directory => Seed(directory, [
            new("2024-01-01T00:00:01Z", "Commit A", Path: "a.txt", Content: "A"),
            new("2024-01-01T00:00:02Z", "Commit B", Path: "b.txt", Content: "B"),
            new("2024-01-01T00:00:03Z", "Commit C", Path: "c.txt", Content: "C"),
        ]));

    private static readonly RepositoryTemplate<History> Conflicting = new(
        "lovelygit-conflicting-rebase-template-",
        directory => Seed(directory, [
            new("2024-01-01T00:00:01Z", "Conflict base", Path: "conflict.txt", Content: "base\n"),
            new("2024-01-01T00:00:02Z", "Current candidate", Path: "conflict.txt", Content: "current\n"),
            new("2024-01-01T00:00:03Z", "Incoming candidate", Path: "conflict.txt", Content: "incoming\n"),
        ]));

    public static TemporaryGitRepository Create(bool conflict = false)
    {
        var template = conflict ? Conflicting : Independent;
        var (directory, history) = template.CreateCopy("lovelygit-rebase-");
        var baseHash = conflict ? history.First : history.Initial;
        return TemporaryGitRepository.CreateFromCopy(directory, baseHash);
    }

    private static History Seed(DirectoryInfo directory, GitTestCommit[] changes)
    {
        var initial = InitializedRepositoryTemplate.CopyInto(directory, "master");
        var commits = GitFastImportFixtureSeeder.SeedLinearCommitsAsync(
                directory.FullName, "refs/heads/master", initial, changes)
            .GetAwaiter().GetResult();
        new GitCliService().ExecuteBufferedAsync(["reset", "--hard"], directory.FullName)
            .GetAwaiter().GetResult();
        File.WriteAllText(Path.Combine(directory.FullName, "global.gitconfig"), string.Empty);
        return new History(initial, commits[0]);
    }

    private readonly record struct History(string Initial, string First);
}
