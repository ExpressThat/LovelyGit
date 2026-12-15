namespace ExpressThat.LovelyGit.Services.Git.Cli;

internal sealed partial class GitCliService
{
    internal async Task<string> ReadTransferConfigAsync(string directory, CancellationToken token)
    {
        // Do not surface raw config output or diagnostics. They can contain
        // credentials, and a no-match exit is a normal empty configuration.
        const string keys = @"^(remote\..*|branch\..*\.(remote|pushremote))$";
        var result = await ExecuteBufferedAsync(
            ["config", "--null", "--includes", "--get-regexp", keys], directory, false, token).ConfigureAwait(false);
        return result.ExitCode switch
        {
            0 => result.StandardOutput,
            1 when result.StandardOutput.Length == 0 && result.StandardError.Length == 0 => string.Empty,
            _ => throw new InvalidOperationException(
                "Could not verify the remote configuration. Check the Git configuration before retrying."),
        };
    }
}
