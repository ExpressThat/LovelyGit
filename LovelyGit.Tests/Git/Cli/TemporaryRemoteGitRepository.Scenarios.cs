namespace LovelyGit.Tests.Git.Cli;

internal sealed partial class TemporaryRemoteGitRepository
{
    private static readonly RepositoryTemplate<string> RefTransferTemplate = new(
        "lovelygit-ref-transfer-template-",
        InitializeRefTransferTemplate);

    // Ref transfers need a real bare remote with the same commit, but no
    // updater checkout or divergent branch history.
    public static TemporaryRemoteGitRepository CreateForRefTransfers() =>
        CreateFromTemplate(RefTransferTemplate, "lovelygit-ref-transfer-");

    private static string InitializeRefTransferTemplate(DirectoryInfo directory)
    {
        var repository = new TemporaryRemoteGitRepository(directory);
        var clone = Directory.CreateDirectory(repository.ClonePath);
        InitializedRepositoryTemplate.CopyInto(clone, "master");
        CopyDirectory(
            new DirectoryInfo(Path.Combine(repository.ClonePath, ".git")),
            Directory.CreateDirectory(repository.BarePath));
        ConvertToBare(repository.BarePath);
        repository.ConfigureClone();
        return directory.FullName;
    }

    private static readonly RepositoryTemplate<string> LocalBranchTemplate = new(
        "lovelygit-local-branch-template-",
        InitializeLocalBranchTemplate);

    // Local checkout tests need tracking refs and config only.
    public static TemporaryRemoteGitRepository CreateForLocalBranches() =>
        CreateFromTemplate(LocalBranchTemplate, "lovelygit-local-branch-");

    private static string InitializeLocalBranchTemplate(DirectoryInfo directory)
    {
        var repository = new TemporaryRemoteGitRepository(directory);
        var clone = Directory.CreateDirectory(repository.ClonePath);
        var initial = InitializedRepositoryTemplate.CopyInto(clone, "master");
        GitFastImportSnapshotSeeder.SeedCommitAsync(
                clone.FullName, "refs/heads/master", initial, "Seed local branch",
                [new GitTestFile("local.txt", "initial")])
            .GetAwaiter().GetResult();
        repository.RunGit(clone.FullName, ["reset", "--hard"]);
        repository.ConfigureClone();
        return directory.FullName;
    }

    private static readonly RepositoryTemplate<string> DivergedTemplate = new(
        "lovelygit-remote-diverged-template-",
        InitializeDivergedTemplate);

    public static TemporaryRemoteGitRepository CreateDiverged() =>
        CreateFromTemplate(DivergedTemplate, "lovelygit-remote-diverged-");

    private static TemporaryRemoteGitRepository CreateFromTemplate(
        RepositoryTemplate<string> template,
        string copyPrefix)
    {
        var (directory, templateRoot) = template.CreateCopy(copyPrefix);
        var repository = new TemporaryRemoteGitRepository(directory);
        RemoteRepositoryTemplate.RetargetConfig(repository.ClonePath, templateRoot, directory.FullName);
        if (Directory.Exists(repository.UpdaterPath))
            RemoteRepositoryTemplate.RetargetConfig(repository.UpdaterPath, templateRoot, directory.FullName);
        return repository;
    }

    private static string InitializeDivergedTemplate(DirectoryInfo directory)
    {
        var repository = new TemporaryRemoteGitRepository(directory);
        var clone = Directory.CreateDirectory(repository.ClonePath);
        var initial = InitializedRepositoryTemplate.CopyInto(clone, "master");
        const string branch = "refs/heads/master";
        var shared = GitFastImportSnapshotSeeder.SeedCommitAsync(
                clone.FullName, branch, initial, "Before divergence",
                [new GitTestFile("local.txt", "initial"), new GitTestFile("remote.txt", "initial")])
            .GetAwaiter().GetResult();
        CopyDirectory(
            new DirectoryInfo(Path.Combine(clone.FullName, ".git")),
            Directory.CreateDirectory(repository.BarePath));
        ConvertToBare(repository.BarePath);
        // Record the lease while both sides agree. Only the bare remote
        // receives the unseen commit, so a stale force-with-lease must fail.
        repository.ConfigureClone();
        GitFastImportSnapshotSeeder.SeedCommitAsync(
                repository.BarePath, branch, shared, "remote change",
                [new GitTestFile("remote.txt", "remote change")])
            .GetAwaiter().GetResult();
        GitFastImportSnapshotSeeder.SeedCommitAsync(
                clone.FullName, branch, shared, "local change",
                [new GitTestFile("local.txt", "local change")])
            .GetAwaiter().GetResult();
        repository.RunGit(clone.FullName, ["reset", "--hard"]);
        return directory.FullName;
    }
}
