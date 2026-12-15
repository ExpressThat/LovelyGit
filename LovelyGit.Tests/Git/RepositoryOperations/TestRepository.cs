using ExpressThat.LovelyGit.Services.Git.Cli;

namespace LovelyGit.Tests.Git.RepositoryOperations;

internal sealed class TestRepository : IDisposable
{
    private static readonly RepositoryTemplate<bool> Template = new(
        "lovelygit-integration-template-",
        InitializeTemplate);
    private static readonly RepositoryTemplate<string> ConflictBranches = new(
        "lovelygit-divergent-template-", directory =>
        {
            Template.CopyInto(directory);
            var repository = new TestRepository(directory, new GitCliService());
            return repository.SeedDivergentCommitsAsync("conflict",
                new GitTestFile("shared.txt", "feature"),
                new GitTestFile("shared.txt", "main")).GetAwaiter().GetResult();
        });
    private readonly DirectoryInfo _directory;

    private static readonly RepositoryTemplate<bool> Staged = new(
        "lovelygit-staged-template-", directory =>
        {
            Template.CopyInto(directory);
            File.WriteAllText(System.IO.Path.Combine(directory.FullName, "shared.txt"), "ready");
            new GitCliService().ExecuteBufferedAsync(["add", "--", "shared.txt"], directory.FullName)
                .GetAwaiter().GetResult();
            return true;
        });

    private TestRepository(DirectoryInfo directory, GitCliService git)
    {
        _directory = directory;
        Git = git;
        Path = directory.FullName;
        Service = new GitRepositoryOperationService(new GitOperationService(git));
    }

    public GitCliService Git { get; }

    public string Path { get; }

    public GitRepositoryOperationService Service { get; }

    public static TestRepository Create()
    {
        var (directory, _) = Template.CreateCopy("lovelygit-integration-");
        return new TestRepository(directory, new GitCliService());
    }

    public static TestRepository CreateStaged()
    {
        var (directory, _) = Staged.CreateCopy("lovelygit-staged-");
        return new TestRepository(directory, new GitCliService());
    }

    public static TestRepository CreateWithConflictBranches(out string incoming)
    {
        var (directory, commit) = ConflictBranches.CreateCopy("lovelygit-conflict-branches-");
        incoming = commit;
        return new TestRepository(directory, new GitCliService());
    }

    private static bool InitializeTemplate(DirectoryInfo directory)
    {
        var repository = new TestRepository(directory, new GitCliService());
        InitializedRepositoryTemplate.InitializeEmpty(repository.Git, directory, "main");
        File.WriteAllText(System.IO.Path.Combine(repository.Path, "shared.txt"), "base");
        repository.RunAsync("add", ".").GetAwaiter().GetResult();
        repository.RunAsync("commit", "-m", "initial").GetAwaiter().GetResult();
        return true;
    }

    private static readonly RepositoryTemplate<bool> Conflicted = new(
        "lovelygit-conflicted-template-", directory =>
        {
            ConflictBranches.CopyInto(directory);
            var repository = new TestRepository(directory, new GitCliService());
            var result = repository.Service.MergeAsync(TestCheckout.At(repository.Path), "conflict", default)
                .GetAwaiter().GetResult();
            Assert.False(result.IsCompleted);
            return true;
        });

    public static TestRepository CreateConflicted()
    {
        var (directory, _) = Conflicted.CreateCopy("lovelygit-conflicted-");
        return new TestRepository(directory, new GitCliService());
    }

    public async Task CommitFileAsync(
        string relativePath,
        string content,
        string message)
    {
        var filePath = System.IO.Path.Combine(Path, relativePath);
        var wasTracked = File.Exists(filePath);
        await File.WriteAllTextAsync(filePath, content);

        if (wasTracked)
        {
            await RunAsync("commit", "-m", message, "--only", "--", relativePath);
            return;
        }

        await RunAsync("add", "--", relativePath);
        await RunAsync("commit", "-m", message);
    }

    public async Task CreateBranchCommitAsync(
        string branchName,
        string relativePath,
        string content)
    {
        var head = await GetHeadHashAsync();
        await GitFastImportFixtureSeeder.SeedLinearCommitsAsync(
            Path,
            $"refs/heads/{branchName}",
            head,
            [new(
                "2024-01-01T00:00:00Z",
                $"{branchName} change",
                Path: relativePath,
                Content: content)]);
        await RunAsync("switch", branchName);
    }

    public async Task<string> SeedDivergentCommitsAsync(
        string branchName,
        GitTestFile branchFile,
        GitTestFile mainFile)
    {
        var baseHash = await GetHeadHashAsync();
        var commits = await GitFastImportSnapshotSeeder.SeedIndependentFileCommitsAsync(
            Path,
            baseHash,
            [branchFile, mainFile]);
        var gitDirectory = System.IO.Path.Combine(Path, ".git");
        RemoteRepositoryTemplate.WriteRef(
            gitDirectory,
            $"refs/heads/{branchName}",
            commits[0]);
        RemoteRepositoryTemplate.WriteRef(
            gitDirectory,
            "refs/heads/main",
            commits[1]);
        await RunAsync("reset", "--hard", "main");
        return commits[0];
    }

    public Task SwitchAsync(string branchName) => RunAsync("switch", branchName);

    public async Task<string> GetHeadHashAsync()
    {
        var gitDirectory = System.IO.Path.Combine(Path, ".git");
        var head = (await File.ReadAllTextAsync(
            System.IO.Path.Combine(gitDirectory, "HEAD"))).Trim();
        const string refPrefix = "ref:";
        if (!head.StartsWith(refPrefix, StringComparison.Ordinal))
        {
            return head;
        }

        var refName = head[refPrefix.Length..].Trim();
        return (await File.ReadAllTextAsync(System.IO.Path.Combine(
            gitDirectory,
            refName.Replace('/', System.IO.Path.DirectorySeparatorChar)))).Trim();
    }

    public Task RunGitAsync(params string[] arguments) => RunAsync(arguments);

    public void Dispose() => RepositoryTemplateLifetime.DeleteDirectory(_directory);

    private async Task RunAsync(params string[] arguments)
    {
        await Git.ExecuteBufferedAsync(
            arguments,
            Path,
            cancellationToken: CancellationToken.None);
    }
}
