using LovelyGit.Tests.Git.Stashes;

namespace LovelyGit.Tests.Git.Cli;

public sealed class GitRepositoryBoundaryTests
{
    [Fact]
    public async Task MissingNestedRepository_CannotStageIntoParent()
    {
        using var parent = TemporaryGitRepository.Create();
        var child = Directory.CreateDirectory(Path.Combine(parent.Path, "former-child"));
        var file = Path.Combine(child.FullName, "work.txt");
        await File.WriteAllTextAsync(file, "keep this edit");
        var index = Path.Combine(parent.Path, ".git", "index");
        var before = await File.ReadAllBytesAsync(index);

        var result = await parent.GitCliService.ExecuteBufferedAsync(
            ["add", "--", "work.txt"], child.FullName, validateExitCode: false);

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("not a git repository", result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(before, await File.ReadAllBytesAsync(index));
        Assert.Equal("keep this edit", await File.ReadAllTextAsync(file));
    }
}
