using CliWrap;
using CliWrap.Buffered;
using ExpressThat.LovelyGit.Services.Git.Cli;
using LovelyGit.Tests.Git.Stashes;

namespace LovelyGit.Tests.Git.Cli;

public sealed class GitCommandEnvironmentTests
{
    [Fact]
    public void TerminalEnvironmentDropsOnlyRepositoryOverrides()
    {
        var environment = new Dictionary<string, string?>
        {
            ["GIT_DIR"] = "previous",
            ["GIT_INDEX_FILE"] = "outside",
            ["GIT_WORK_TREE"] = "other",
            ["GIT_CONFIG_GLOBAL"] = "user-config",
            ["GIT_AUTHOR_NAME"] = "Example",
            ["PATH"] = "tools",
        };

        GitRepositoryEnvironment.ClearInheritedPaths(environment);

        Assert.Equal(3, environment.Count);
        Assert.Equal("user-config", environment["GIT_CONFIG_GLOBAL"]);
        Assert.Equal("Example", environment["GIT_AUTHOR_NAME"]);
        Assert.Equal("tools", environment["PATH"]);
    }

    [Fact]
    public async Task MissingNestedRepositoryCannotStageThroughAnInheritedGitDirectory()
    {
        using var parent = TemporaryGitRepository.Create();
        var selected = Directory.CreateDirectory(Path.Combine(parent.Path, "former child"));
        var file = Path.Combine(selected.FullName, "candidate.txt");
        File.WriteAllText(file, "unsaved changes");
        var index = IndexPath(parent);
        var original = File.ReadAllBytes(index);
        var command = parent.GitCliService.CreateCommand(
            ["add", "--", "candidate.txt"], selected.FullName, validateExitCode: false);

        var result = await RunWithInheritedVariablesAsync(command, new()
        {
            ["GIT_DIR"] = Path.Combine(parent.Path, ".git"),
            ["GIT_WORK_TREE"] = selected.FullName,
        });

        Assert.Equal(original, File.ReadAllBytes(index));
        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("not a git repository", result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("unsaved changes", File.ReadAllText(file));
        Assert.False(Directory.Exists(Path.Combine(selected.FullName, ".git")));
        Assert.False(File.Exists(index + ".lock"));
    }

    [Fact]
    public async Task StageWritesOnlyTheSelectedIndexDespiteAnInheritedAlternateIndex()
    {
        using var selected = TemporaryGitRepository.Create();
        using var other = TemporaryGitRepository.Create();
        var otherIndex = IndexPath(other);
        var original = File.ReadAllBytes(otherIndex);
        const string name = "new-file.txt";
        File.WriteAllText(Path.Combine(selected.Path, name), "only here");
        var command = selected.GitCliService.CreateCommand(
            ["add", "--", name], selected.Path, validateExitCode: false);

        var result = await RunWithInheritedVariablesAsync(command, new()
        {
            ["GIT_INDEX_FILE"] = otherIndex,
        });

        Assert.True(result.ExitCode == 0, result.StandardError);
        Assert.Equal(original, File.ReadAllBytes(otherIndex));
        Assert.True(File.ReadAllBytes(IndexPath(selected)).AsSpan().IndexOf("new-file.txt\0"u8) >= 0);
        Assert.False(File.Exists(Path.Combine(other.Path, name)));
        Assert.False(File.Exists(otherIndex + ".lock"));
    }

    [Fact]
    public void CommandClearsRepositoryPathsAndPreservesExplicitOperationSettings()
    {
        var command = new GitCliService().CreateCommand(["status"], environmentVariables:
            new Dictionary<string, string?>
            {
                ["GIT_SEQUENCE_EDITOR"] = "custom-editor",
                ["GIT_AUTHOR_NAME"] = "Test Author",
                ["GIT_CONFIG_GLOBAL"] = "test-config",
            });

        var environment = command.EnvironmentVariables;
        Assert.Equal("custom-editor", environment["GIT_SEQUENCE_EDITOR"]);
        Assert.Equal("Test Author", environment["GIT_AUTHOR_NAME"]);
        Assert.Equal("test-config", environment["GIT_CONFIG_GLOBAL"]);
        foreach (var key in new[]
                 {
                     "GIT_DIR", "GIT_WORK_TREE", "GIT_INDEX_FILE", "GIT_COMMON_DIR", "GIT_OBJECT_DIRECTORY",
                     "GIT_ALTERNATE_OBJECT_DIRECTORIES", "GIT_QUARANTINE_PATH", "GIT_NAMESPACE", "GIT_PREFIX",
                     "GIT_SHALLOW_FILE", "GIT_GRAFT_FILE", "GIT_IMPLICIT_WORK_TREE", "GIT_CONFIG",
                     "GIT_LITERAL_PATHSPECS", "GIT_GLOB_PATHSPECS", "GIT_NOGLOB_PATHSPECS", "GIT_ICASE_PATHSPECS",
                 })
        {
            Assert.True(environment.TryGetValue(key, out var value), key);
            Assert.Null(value);
        }
    }

    private static string IndexPath(TemporaryGitRepository repository) =>
        Path.Combine(repository.Path, ".git", "index");

    // Apply the command's actual environment overlay to a synthetic parent.
    // Never change process-wide variables while other tests are using Git.
    private static Task<BufferedCommandResult> RunWithInheritedVariablesAsync(
        Command command, Dictionary<string, string?> inherited)
    {
        foreach (var (key, value) in command.EnvironmentVariables)
        {
            inherited[key] = value;
        }

        return command.WithEnvironmentVariables(inherited).ExecuteBufferedAsync();
    }
}
