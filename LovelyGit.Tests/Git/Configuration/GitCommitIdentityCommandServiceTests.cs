using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.Configuration;
using LovelyGit.Tests.Git.WorkingTree;

namespace LovelyGit.Tests.Git.Configuration;

public sealed class GitCommitIdentityCommandServiceTests
{
    [Fact]
    public async Task SaveAndClearAsync_ManageOnlyRepositoryIdentity()
    {
        using var repository = TestIdentityRepository.Create(withGit: true);
        var resolve = TestCheckout.At(repository.Path);
        var service = CreateService(repository.CreateOptions());
        var config = Path.Combine(repository.Path, ".git", "config");
        const string other = "[user]\n\tsigningkey = example-key\n[remote \"upstream\"]\n\turl = local-path\n";
        await File.AppendAllTextAsync(config, other);

        var saved = await service.SaveAsync(
            resolve,
            "LovelyGit User",
            "user@example.test",
            CancellationToken.None);

        Assert.Equal("LovelyGit User", saved.Name);
        Assert.Equal("user@example.test", saved.Email);
        Assert.Equal(GitIdentityValueSource.Repository, saved.NameSource);
        Assert.True(saved.HasRepositoryOverride);
        Assert.Equal("LovelyGit User", (await GitTestProcess.RunAsync(
            repository.Path, "config", "--local", "--get-all", "user.name")).Trim());
        Assert.Contains("signingkey = example-key", await File.ReadAllTextAsync(config));

        var cleared = await service.ClearAsync(resolve, CancellationToken.None);

        Assert.False(cleared.HasRepositoryOverride);
        var localConfig = await File.ReadAllTextAsync(
            System.IO.Path.Combine(repository.Path, ".git", "config"));
        Assert.DoesNotContain("LovelyGit User", localConfig, StringComparison.Ordinal);
        Assert.DoesNotContain("user@example.test", localConfig, StringComparison.Ordinal);
        Assert.Contains("signingkey = example-key", localConfig);
        Assert.Contains("url = local-path", localConfig);
        Assert.False(File.Exists(config + ".lock"));
    }

    [Fact]
    public async Task MalformedConfigCannotPublishEitherFieldAndCanBeRetriedAfterRepair()
    {
        using var repo = TestIdentityRepository.Create(withGit: true);
        var config = Path.Combine(repo.GitDirectory, "config");
        var original = await File.ReadAllTextAsync(config);
        var broken = original + "[user\nname = unfinished\n";
        await File.WriteAllTextAsync(config, broken);
        var service = CreateService(repo.CreateOptions());
        var resolve = TestCheckout.At(repo.Path);
        var error = await Assert.ThrowsAsync<GitOperationException>(() =>
            service.SaveAsync(resolve, "Sam", "sam@example.test", default));
        Assert.Contains("repository-local Git configuration", error.Message);
        Assert.Equal(broken, await File.ReadAllTextAsync(config));
        Assert.False(File.Exists(config + ".lock"));
        Assert.Empty(Directory.EnumerateFiles(repo.GitDirectory, ".lovelygit-identity-*"));
        await File.WriteAllTextAsync(config, original);
        var retry = await service.SaveAsync(resolve, "Sam", "sam@example.test", default);
        Assert.Equal("Sam", retry.Name);
        Assert.Equal("sam@example.test", retry.Email);
    }

    [Theory]
    [InlineData("", "user@example.test", "Enter the name")]
    [InlineData("User", "not-an-email", "valid commit email")]
    [InlineData("Line\nBreak", "user@example.test", "line break")]
    [InlineData("Name\0Value", "user@example.test", "NUL")]
    [InlineData("Name <tag>", "user@example.test", "angle brackets")]
    [InlineData("User", "not\0ok@example.test", "valid commit email")]
    [InlineData("User", "", "Enter the email")]
    [InlineData("User", "Other <user@example.test>", "valid commit email")]
    public async Task SaveAsync_RejectsInvalidIdentity(
        string name,
        string email,
        string expectedMessage)
    {
        var directory = Directory.CreateTempSubdirectory("lovelygit-invalid-identity-");
        var sentinel = Path.Combine(directory.FullName, "sentinel.txt");
        await File.WriteAllTextAsync(sentinel, "unchanged");

        try
        {
            var exception = await Assert.ThrowsAsync<ArgumentException>(() =>
                CreateService().SaveAsync(TestCheckout.At(directory.FullName), name, email, CancellationToken.None));

            Assert.Contains(expectedMessage, exception.Message, StringComparison.OrdinalIgnoreCase);
            Assert.Equal("unchanged", await File.ReadAllTextAsync(sentinel));
            Assert.False(Directory.Exists(Path.Combine(directory.FullName, ".git")));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private static GitCommitIdentityCommandService CreateService(GitIdentityReadOptions? options = null) => new(
        new GitOperationService(new GitCliService()),
        options == null ? new NativeGitCommitIdentityReader() : new NativeGitCommitIdentityReader(options));
}
