# Git CLI Service Usage

`GitCliService` resolves the packaged Git executable and creates configured CliWrap commands.
It should be injected anywhere backend code needs to run Git as a process.

```csharp
using ExpressThat.LovelyGit.Services.Git.Cli;

internal sealed class ExampleGitCommand
{
    private readonly GitCliService _gitCliService;

    public ExampleGitCommand(GitCliService gitCliService)
    {
        _gitCliService = gitCliService;
    }

    public async Task<string> ReadStatusAsync(string repositoryPath, CancellationToken cancellationToken)
    {
        var result = await _gitCliService.ExecuteBufferedAsync(
            ["status", "--short", "--branch"],
            workingDirectory: repositoryPath,
            cancellationToken: cancellationToken);

        return result.StandardOutput;
    }
}
```

For commands where Git may return a meaningful non-zero exit code, disable validation and inspect
the result yourself.

```csharp
var result = await _gitCliService.ExecuteBufferedAsync(
    ["diff", "--quiet"],
    workingDirectory: repositoryPath,
    validateExitCode: false,
    cancellationToken: cancellationToken);

var hasDifferences = result.ExitCode == 1;
```

For large output, create a CliWrap command directly and use streaming pipes instead of buffering.

```csharp
using CliWrap;

var command = _gitCliService.CreateCommand(
    ["log", "--format=%H"],
    workingDirectory: repositoryPath);

await command
    .WithStandardOutputPipe(PipeTarget.ToDelegate(line =>
    {
        // Process each output chunk without keeping the whole command output in memory.
    }))
    .ExecuteAsync(cancellationToken);
```

The service automatically:

- Chooses the packaged Git binary for Windows, Linux, or macOS.
- Prepends packaged Git helper directories to `PATH`.
- Sets `GIT_TERMINAL_PROMPT=0` so background commands do not block waiting for credentials.
- Clears inherited repository paths before applying explicit operation settings. This keeps a shell’s `GIT_DIR`, `GIT_WORK_TREE` or `GIT_INDEX_FILE` from redirecting actions into a different checkout.
- Limits upward repository discovery to the selected folder. Pass the root of the working tree as the working directory for repository commands. A nested checkout can disappear between a UI check and the command.
- Falls back to PATH only for development if packaged Git is unavailable.

The [Git hooks documentation](https://git-scm.com/docs/githooks#_description) explains why a child process can inherit settings for another repository. `GitRepositoryEnvironment` handles the path overrides for both Git commands and terminal launchers. Normal author identity, credential helpers and global configuration remain available. Only provide trusted overrides for the operation being run, such as the sequence editor for interactive rebase.
