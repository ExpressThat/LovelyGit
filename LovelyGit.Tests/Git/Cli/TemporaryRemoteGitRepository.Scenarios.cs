namespace LovelyGit.Tests.Git.Cli;

internal sealed partial class TemporaryRemoteGitRepository
{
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
