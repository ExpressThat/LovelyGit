using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.Configuration;

namespace LovelyGit.Tests.Git.Configuration;

public sealed class GitIdentityProfileTests
{
    [Theory]
    [InlineData("topic/*", "Fallback")]
    [InlineData("topic/**", "Branch Profile")]
    [InlineData("topic/", "Branch Profile")]
    [InlineData("**/leaf", "Branch Profile")]
    [InlineData("topic/?/leaf", "Branch Profile")]
    public async Task ABranchProfileUsesTheSamePathBoundariesAsGit(string pattern, string expected)
    {
        using var repo = TestIdentityRepository.Create(withGit: true);
        File.WriteAllText(Path.Combine(repo.GitDirectory, "HEAD"), "ref: refs/heads/topic/a/leaf\n");
        File.WriteAllText(Path.Combine(repo.GitDirectory, "profile"), "[user]\nname = Branch Profile\n");
        await repo.AppendLocalConfigAsync(
            $"[user]\nname = Fallback\n[includeIf \"onbranch:{pattern}\"]\npath = profile\n");
        var actual = await Git(repo).ExecuteBufferedAsync(["config", "--get", "user.name"], repo.Path);
        Assert.Equal(expected, actual.StandardOutput.Trim());
        var identity = await new NativeGitCommitIdentityReader().ReadAsync(repo.Path, repo.CreateOptions(), default);
        Assert.Equal(expected, identity.Name);
    }

    [Fact]
    public async Task AuthorFieldsWinOverUserAndCommitterFields()
    {
        using var repo = TestIdentityRepository.Create(withGit: true);
        await repo.AppendLocalConfigAsync("[author]\nname = Author\nemail = a@example.test\n" +
            "[user]\nname = Default\nemail = user@example.test\n");
        var reader = new NativeGitCommitIdentityReader();
        var result = await Git(repo).ExecuteBufferedAsync(["var", "GIT_AUTHOR_IDENT"], repo.Path);
        Assert.StartsWith("Author <a@example.test>", result.StandardOutput);
        var configured = await reader.ReadAsync(repo.Path, repo.CreateOptions(), default);
        Assert.Equal("Author", configured.Name);
        Assert.Equal("a@example.test", configured.Email);

        var explicitAuthor = await reader.ReadAsync(repo.Path, repo.CreateOptions(
            new Dictionary<string, string?>
            {
                ["GIT_AUTHOR_NAME"] = "Chosen Author",
                ["GIT_COMMITTER_NAME"] = "Other",
                ["GIT_COMMITTER_EMAIL"] = "other@example.test",
            }), default);
        Assert.Equal("Chosen Author", explicitAuthor.Name);
        Assert.Equal(GitIdentityValueSource.Environment, explicitAuthor.NameSource);
        Assert.Equal("a@example.test", explicitAuthor.Email);
        Assert.Equal(GitIdentityValueSource.Repository, explicitAuthor.EmailSource);
    }

    private static GitCliService Git(TestIdentityRepository repo) => new(new Dictionary<string, string?>
    {
        ["GIT_CONFIG_NOSYSTEM"] = "1",
        ["GIT_CONFIG_GLOBAL"] = repo.GlobalConfigPath,
        ["GIT_CONFIG_COUNT"] = "0",
        ["GIT_AUTHOR_NAME"] = null,
        ["GIT_AUTHOR_EMAIL"] = null,
        ["GIT_COMMITTER_NAME"] = null,
        ["GIT_COMMITTER_EMAIL"] = null,
    });
}
