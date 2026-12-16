using ExpressThat.LovelyGit.Services.Git.Configuration;
using LovelyGit.Tests.Git.WorkingTree;

namespace LovelyGit.Tests.Git.Configuration;

public sealed class GitIdentitySyntaxTests
{
    [Theory]
    [InlineData("[user] # identity\nname = Right\n[remote \"demo\"] ; URL\nname = Wrong\n", "Right")]
    [InlineData("[user]\nname = First\n[user \"team\"]\nname = Wrong\n", "First")]
    [InlineData("[user]\nname = One \"Two#;\" Three#trailing comment\n", "One Two#; Three")]
    [InlineData("[user]\nname = R \\\"Q\\\" \\\\ Dev\n", "R \"Q\" \\ Dev")]
    [InlineData("[user]\nname = Pat \\\nSmith\n", "Pat Smith")]
    [InlineData("[user]\nname = Real\n[alias]\ntool = demo\\\n[user]\nname = Wrong\n", "Real")]
    [InlineData("[user]\nname = One\n[user] name = Two\n", "Two")]
    public async Task ConfigSyntaxDoesNotChangeTheDisplayedIdentity(string text, string expected)
    {
        using var repo = TestIdentityRepository.Create();
        await repo.AppendLocalConfigAsync(text);
        var actual = await GitTestProcess.RunAsync(
            repo.Path, "config", "--file", Path.Combine(repo.GitDirectory, "config"), "--get", "user.name");
        Assert.Equal(expected, actual.TrimEnd('\r', '\n'));
        var identity = await new NativeGitCommitIdentityReader().ReadAsync(
            repo.Path, repo.CreateOptions(), default);
        Assert.Equal(expected, identity.Name);
    }

    [Fact]
    public async Task BareRelativeIncludeIsRelativeToItsOwnFile()
    {
        using var repo = TestIdentityRepository.Create();
        var sub = Directory.CreateDirectory(Path.Combine(repo.GitDirectory, "sub"));
        File.WriteAllText(Path.Combine(sub.FullName, "profile"), "[user]\nname = Nest\n");
        File.WriteAllText(Path.Combine(sub.FullName, "base"), "[include]\npath = profile\n");
        await repo.AppendLocalConfigAsync("[include]\npath = sub/base\n");
        var identity = await new NativeGitCommitIdentityReader().ReadAsync(
            repo.Path, repo.CreateOptions(), default);
        Assert.Equal("Nest", identity.Name);
    }

    [Fact]
    public async Task LastWorktreeConfigSettingWins()
    {
        using var repo = TestIdentityRepository.Create();
        File.WriteAllText(Path.Combine(repo.GitDirectory, "config.worktree"), "[user]\nname = This Worktree\n");
        await repo.AppendLocalConfigAsync("[extensions]\nworktreeConfig = false\nworktreeConfig = true\n");
        var reader = new NativeGitCommitIdentityReader();
        var enabled = await reader.ReadAsync(repo.Path, repo.CreateOptions(), default);
        Assert.Equal("This Worktree", enabled.Name);
        await repo.AppendLocalConfigAsync("[extensions]\nworktreeConfig = false\n");
        var disabled = await reader.ReadAsync(repo.Path, repo.CreateOptions(), default);
        Assert.Null(disabled.Name);
    }
}
