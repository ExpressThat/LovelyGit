using System.Text;
using CliWrap;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.CommitSearch;
using LovelyGit.Tests.Git.Branches;

namespace LovelyGit.Tests.Git.CommitSearch;

public sealed partial class CommitSearchServiceSessionTests
{
    private const int CommitCount = 66;
    private static readonly RepositoryTemplate<bool> Template = new(
        "lovelygit-search-session-template-",
        directory => InitializeHistory(directory, packed: true),
        prewarmCopies: 1);

    internal static DirectoryInfo CopyHistory(string prefix) => Template.CreateCopy(prefix).Directory;

    [Fact]
    public async Task SearchAsync_RetainsConsumesAndExpiresPartialSessions()
    {
        var (directory, _) = Template.CreateCopy("lovelygit-search-session-");
        try
        {
            using var service = new CommitSearchService(TimeSpan.FromMilliseconds(100));
            var repositoryId = Guid.NewGuid();
            Assert.False(service.ExpirationScheduled);

            var initial = await SearchAsync(service, repositoryId, directory.FullName, deep: false);

            Assert.True(initial.IsPartial);
            Assert.Equal(64, initial.ScannedCommitCount);
            Assert.Equal(1, service.RetainedSessionCount);
            Assert.True(service.ExpirationScheduled);

            var deep = await SearchAsync(service, repositoryId, directory.FullName, deep: true);

            Assert.False(deep.IsPartial);
            Assert.Equal(CommitCount, deep.ScannedCommitCount);
            Assert.Equal(0, service.RetainedSessionCount);
            Assert.False(service.ExpirationScheduled);

            await SearchAsync(service, repositoryId, directory.FullName, deep: false);
            await WaitForNoRetainedSessionsAsync(service);
            Assert.Equal(0, service.RetainedSessionCount);
            Assert.False(service.ExpirationScheduled);
        }
        finally
        {
            TemporaryGitDirectory.Delete(directory);
        }
    }

    [Fact]
    public async Task DeepSearchUsesTheNewCheckoutWhenTheSavedPathIsRepointed()
    {
        var (directory, _) = Template.CreateCopy("lovelygit-search-repoint-");
        try
        {
            var admin = directory.CreateSubdirectory(Path.Combine(".git", "worktrees", "linked"));
            File.WriteAllText(Path.Combine(admin.FullName, "HEAD"), "ref: refs/heads/master\n");
            File.WriteAllText(Path.Combine(admin.FullName, "commondir"), "../..\n");
            var selected = directory.CreateSubdirectory("linked");
            var marker = Path.Combine(selected.FullName, ".git");
            File.WriteAllText(marker, "gitdir: ../.git/worktrees/linked\n");
            using var service = new CommitSearchService();
            var id = Guid.NewGuid();
            var initial = await SearchAsync(service, id, selected.FullName, deep: false);
            Assert.True(initial.IsPartial);
            Assert.Equal("newest session needle", Assert.Single(initial.Results).Subject);

            InitializedRepositoryTemplate.CopyInto(directory.CreateSubdirectory("replacement"));
            File.WriteAllText(marker, "gitdir: ../replacement/.git\n");
            var current = await SearchAsync(service, id, selected.FullName, deep: true);

            Assert.Empty(current.Results);
            Assert.Equal(1, current.ScannedCommitCount);
            Assert.False(current.IsPartial);
            Assert.Equal(0, service.RetainedSessionCount);
            Assert.Equal("gitdir: ../replacement/.git\n", File.ReadAllText(marker));
        }
        finally
        {
            TemporaryGitDirectory.Delete(directory);
        }
    }

    [Fact]
    public async Task MissingLinkedFolderCannotResumeASearchFromSurvivingMetadata()
    {
        var (directory, _) = Template.CreateCopy("lovelygit-search-offline-");
        try
        {
            var selected = directory.CreateSubdirectory("linked");
            File.WriteAllText(Path.Combine(selected.FullName, ".git"), "gitdir: ../.git\n");
            using var service = new CommitSearchService();
            var id = Guid.NewGuid();
            var initial = await SearchAsync(service, id, selected.FullName, deep: false);
            Assert.True(initial.IsPartial);
            var away = Path.Combine(directory.FullName, "offline");
            Directory.Move(selected.FullName, away);
            await Assert.ThrowsAnyAsync<IOException>(() =>
                SearchAsync(service, id, selected.FullName, deep: true));
            Assert.False(Directory.Exists(selected.FullName));
            Assert.Equal(0, service.RetainedSessionCount);
            Assert.False(service.ExpirationScheduled);

            Directory.Move(away, selected.FullName);
            var retry = await SearchAsync(service, id, selected.FullName, deep: true);
            Assert.Equal(CommitCount, retry.ScannedCommitCount);
            Assert.Equal("newest session needle", Assert.Single(retry.Results).Subject);
        }
        finally
        {
            TemporaryGitDirectory.Delete(directory);
        }
    }

    [Fact]
    public async Task Cancel_ReleasesARetainedPartialSessionImmediately()
    {
        var (directory, _) = Template.CreateCopy("lovelygit-search-cancel-");
        try
        {
            using var service = new CommitSearchService(TimeSpan.FromSeconds(30));
            var repositoryId = Guid.NewGuid();
            var initial = await SearchAsync(service, repositoryId, directory.FullName, deep: false);
            Assert.True(initial.IsPartial);
            Assert.Equal(1, service.RetainedSessionCount);

            service.Cancel(repositoryId);

            Assert.Equal(0, service.RetainedSessionCount);
            Assert.False(service.ExpirationScheduled);
            service.Cancel(repositoryId);
            Assert.Equal(0, service.RetainedSessionCount);
        }
        finally
        {
            TemporaryGitDirectory.Delete(directory);
        }
    }

    private static Task<CommitSearchResponse> SearchAsync(
        CommitSearchService service,
        Guid repositoryId,
        string repositoryPath,
        bool deep) =>
        service.SearchAsync(
            repositoryId,
            repositoryPath,
            "newest session needle",
            string.Empty,
            string.Empty,
            null,
            null,
            10,
            deep);

    internal static bool InitializeHistory(DirectoryInfo directory, bool packed)
    {
        var git = new GitCliService();
        InitializedRepositoryTemplate.InitializeEmpty(git, directory, "master");
        // Most tests copy a single pack and index. The loose benchmark keeps the same history.
        var setting = packed ? "fastimport.unpackLimit=1" : "fastimport.unpackLimit=100";
        git.CreateCommand(["-c", setting, "fast-import", "--quiet"], directory.FullName)
            .WithStandardInputPipe(PipeSource.FromString(BuildFastImport(), Encoding.UTF8))
            .ExecuteAsync()
            .GetAwaiter()
            .GetResult();
        return true;
    }

    private static string BuildFastImport()
    {
        var import = new StringBuilder(CommitCount * 180);
        for (var index = 0; index < CommitCount; index++)
        {
            var subject = index == CommitCount - 1
                ? "newest session needle"
                : $"commit {index}";
            import.AppendLine("commit refs/heads/master")
                .Append("mark :").AppendLine((index + 1).ToString())
                .Append("author LovelyGit Test <test@example.invalid> ")
                .Append(1_700_000_000 + index).AppendLine(" +0000")
                .Append("committer LovelyGit Test <test@example.invalid> ")
                .Append(1_700_000_000 + index).AppendLine(" +0000")
                .Append("data ").AppendLine(Encoding.UTF8.GetByteCount(subject).ToString())
                .AppendLine(subject);
            if (index > 0) import.Append("from :").AppendLine(index.ToString());
            import.AppendLine();
        }
        return import.AppendLine("done").ToString().ReplaceLineEndings("\n");
    }

    private static async Task WaitForNoRetainedSessionsAsync(CommitSearchService service)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(2);
        while (service.RetainedSessionCount > 0 && DateTime.UtcNow < deadline)
        {
            await Task.Delay(25);
        }
    }
}
