using CliWrap.Buffered;
using ExpressThat.LovelyGit.Services.Git.Cli;

namespace ExpressThat.LovelyGit.Services.Git.WorkingTree;

internal interface IConflictMergeToolRunner
{
    Task<ConflictMergeToolResult> RunAsync(
        ConflictToolSnapshot snapshot, string gitDirectory, string path, CancellationToken cancellationToken);
}

internal sealed record ConflictMergeToolResult(
    int ExitCode,
    string StandardOutput,
    string StandardError);

internal sealed class GitConflictMergeToolRunner(GitCliService git) : IConflictMergeToolRunner
{
    public async Task<ConflictMergeToolResult> RunAsync(
        ConflictToolSnapshot snapshot, string gitDirectory, string path, CancellationToken cancellationToken)
    {
        var result = await git.CreateCommand(
                ["mergetool", "--no-prompt", "--", path],
                snapshot.WorkTreeDirectory,
                validateExitCode: false,
                snapshot.EnvironmentForGit(gitDirectory))
            .ExecuteBufferedAsync(cancellationToken).ConfigureAwait(false);
        return new ConflictMergeToolResult(result.ExitCode, result.StandardOutput, result.StandardError);
    }
}
