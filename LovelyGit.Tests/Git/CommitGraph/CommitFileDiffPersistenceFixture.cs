using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.CommitGraph;
using ExpressThat.LovelyGit.Services.Git.CommitGraph.Models;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

namespace LovelyGit.Tests.Git.CommitGraph;

internal sealed class FakeCache : ICommitFileDiffCache
{
    public Func<CommitFileDiffResponse?> Get { get; set; } = static () => null;
    public Func<CommitFileDiffResponse, CancellationToken, Task> Save { get; set; } =
        static (_, _) => Task.CompletedTask;

    public Func<CommitDiffKey, Task<CommitFileDiffResponse?>>? Lookup { get; init; }
    public List<CommitDiffKey> Removed { get; } = [];
    public int Clears { get; private set; }

    public Task<CommitFileDiffResponse?> GetAsync(CommitDiffKey key, CancellationToken cancellationToken) =>
        Lookup?.Invoke(key) ?? Task.FromResult(Get());

    public Task<bool> HasAsync(CommitDiffKey key, CancellationToken cancellationToken) => Task.FromResult(Get() is not null);

    public Task SaveAsync(CommitDiffKey key, CommitFileDiffResponse response, CancellationToken cancellationToken) => Save(response, cancellationToken);

    public Task RemoveAsync(CommitDiffKey key, CancellationToken cancellationToken)
    {
        Removed.Add(key);
        return Task.CompletedTask;
    }

    public Task ClearAsync(
        Guid repositoryId,
        string commitHash,
        CancellationToken cancellationToken)
    {
        Clears++;
        return Task.CompletedTask;
    }
}

internal sealed class RepositoryFixture : IDisposable
{
    public const string Previous = "before % 日本語.txt";
    private static readonly RepositoryTemplate<GitObjectId> Template = new(
        "lovelygit-file-diff-persistence-template-",
        Initialize);
    private readonly DirectoryInfo _directory;

    private RepositoryFixture(DirectoryInfo directory, GitObjectId commitId)
    {
        _directory = directory;
        CommitId = commitId;
    }

    public string Path => _directory.FullName;
    public GitObjectId CommitId { get; }

    public static RepositoryFixture Create()
    {
        var (directory, commitId) = Template.CreateCopy("lovelygit-file-diff-persistence-");
        return new RepositoryFixture(directory, commitId);
    }

    public void Dispose()
    {
        foreach (var file in _directory.EnumerateFiles("*", SearchOption.AllDirectories))
        {
            file.Attributes = FileAttributes.Normal;
        }

        _directory.Delete(true);
    }

    private static GitObjectId Initialize(DirectoryInfo directory)
    {
        InitializedRepositoryTemplate.CopyInto(directory);
        File.WriteAllText(System.IO.Path.Combine(directory.FullName, "sample.txt"), "before\n");
        File.WriteAllText(System.IO.Path.Combine(directory.FullName, Previous), "legacy\n");
        Run(directory, ["add", "sample.txt", Previous]);
        Run(directory, ["commit", "-m", "Add sample"]);
        File.WriteAllText(System.IO.Path.Combine(directory.FullName, "sample.txt"), "after\nadded\n");
        File.Delete(System.IO.Path.Combine(directory.FullName, Previous));
        Run(directory, ["add", "sample.txt", Previous]);
        Run(directory, ["commit", "-m", "Change sample"]);
        return GitObjectId.Parse(File.ReadAllText(
            System.IO.Path.Combine(directory.FullName, ".git", "refs", "heads", "main")).Trim());
    }

    private static CliWrap.Buffered.BufferedCommandResult Run(
        DirectoryInfo directory,
        IReadOnlyList<string> arguments) =>
        new GitCliService().ExecuteBufferedAsync(arguments, directory.FullName)
            .GetAwaiter().GetResult();
}
