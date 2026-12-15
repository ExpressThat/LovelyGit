namespace LovelyGit.Tests.Git.Cli;

internal sealed partial class TemporaryRemoteGitRepository
{
    private static readonly RepositoryTemplate<string> LocalBranchTemplate = new(
        "lovelygit-local-branch-template-",
        InitializeLocalBranchTemplate);

    // Switching and setting tracking information need the remote config and
    // its tracking refs. Transfers still use the full bare and updater fixture.
    public static TemporaryRemoteGitRepository CreateForLocalBranches()
    {
        var (directory, templateRoot) = LocalBranchTemplate.CreateCopy("lovelygit-local-branch-");
        var repository = new TemporaryRemoteGitRepository(directory);
        RemoteRepositoryTemplate.RetargetConfig(repository.ClonePath, templateRoot, directory.FullName);
        return repository;
    }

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
        return RetargetCopy(directory, templateRoot);
    }

    private static TemporaryRemoteGitRepository RetargetCopy(DirectoryInfo directory, string templateRoot)
    {
        var repository = new TemporaryRemoteGitRepository(directory);
        RemoteRepositoryTemplate.RetargetConfig(
            repository.ClonePath, templateRoot, directory.FullName);
        RemoteRepositoryTemplate.RetargetConfig(
            repository.UpdaterPath, templateRoot, directory.FullName);
        return repository;
    }

    private static string InitializeDivergedTemplate(DirectoryInfo directory)
    {
        var repository = RetargetCopy(directory, Template.CopyInto(directory));
        repository.Commit(repository.ClonePath, "local.txt", "local change");
        repository.CommitAndPushFromUpdater("remote.txt", "remote change");
        return directory.FullName;
    }
}
