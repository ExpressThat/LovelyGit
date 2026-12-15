using LovelyGit.Tests.Git.WorkingTree;

namespace LovelyGit.Tests.Git.Bisect;

internal sealed class BisectRepository : IDisposable
{
    private static readonly RepositoryTemplate<List<string>> Template = new(
        "lovelygit-bisect-template-",
        directory => CreateHistoryAsync(directory.FullName).GetAwaiter().GetResult());
    private readonly DirectoryInfo _directory;

    private BisectRepository(DirectoryInfo directory, List<string> commits)
    {
        _directory = directory;
        Commits = [.. commits];
    }

    public List<string> Commits { get; }
    public string Path => _directory.FullName;

    internal static IReadOnlyList<string> CopyInto(string root) =>
        Template.CopyInto(new DirectoryInfo(root));

    public static BisectRepository Create()
    {
        var (directory, commits) = Template.CreateCopy("lovelygit-bisect-");
        return new BisectRepository(directory, commits);
    }

    public void Dispose() => RepositoryTemplateLifetime.DeleteDirectory(_directory);

    private static async Task<List<string>> CreateHistoryAsync(string repositoryPath)
    {
        var baseHash = InitializedRepositoryTemplate.CopyInto(
            new DirectoryInfo(repositoryPath));
        var contents = Enumerable.Range(0, 5)
            .Select(index => $"{(index < 2 ? "good" : "bad")} revision {index}\n")
            .ToArray();
        var commits = await GitFastImportFixtureSeeder.SeedLinearFileHistoryAsync(
            repositoryPath, "refs/heads/main", baseHash, "behavior.txt", contents);
        await GitTestProcess.RunAsync(repositoryPath, "reset", "--hard", "main");
        return commits.ToList();
    }

    public void AssertOnMain()
    {
        var git = System.IO.Path.Combine(Path, ".git");
        Assert.Equal("ref: refs/heads/main", File.ReadAllText(System.IO.Path.Combine(git, "HEAD")).Trim());
        Assert.Equal(Commits[^1], File.ReadAllText(System.IO.Path.Combine(git, "refs", "heads", "main")).Trim());
    }
}
