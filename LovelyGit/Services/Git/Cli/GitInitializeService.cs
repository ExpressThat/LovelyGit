using CliWrap.Buffered;

namespace ExpressThat.LovelyGit.Services.Git.Cli;

internal sealed class GitInitializeService
{
    private readonly GitCliService _gitCliService;

    public GitInitializeService(GitCliService gitCliService)
    {
        _gitCliService = gitCliService;
    }

    public async Task<string> InitializeAsync(
        string parentPath,
        string directoryName,
        string initialBranchName,
        CancellationToken cancellationToken,
        IReadOnlyDictionary<string, string?>? commitEnvironment = null)
    {
        var destination = new RepositoryDestination(parentPath, directoryName);
        var branch = NormalizeBranchName(initialBranchName);
        return await destination.CreateAsync(async staging =>
        {
            var result = await _gitCliService.ExecuteBufferedAsync(
                    ["init", $"--initial-branch={branch}", "--", staging],
                    destination.Parent,
                    validateExitCode: false,
                    cancellationToken)
                .ConfigureAwait(false);
            if (result.ExitCode != 0)
            {
                throw new InvalidOperationException(ErrorMessage(result, "Git init failed."));
            }

            if (!Directory.Exists(Path.Combine(staging, ".git")))
            {
                throw new InvalidDataException("Git init completed without creating a repository.");
            }

            var commit = await _gitCliService
                .CreateCommand(
                    ["commit", "--allow-empty", "--no-gpg-sign", "--message", "Initial commit"],
                    staging,
                    validateExitCode: false,
                    commitEnvironment)
                .ExecuteBufferedAsync(cancellationToken)
                .ConfigureAwait(false);
            if (commit.ExitCode != 0)
            {
                throw new InvalidOperationException(ErrorMessage(
                    commit,
                    "Could not create the initial commit. Configure your Git author name and email, then retry."));
            }
        }, cancellationToken).ConfigureAwait(false);
    }

    private static string NormalizeBranchName(string initialBranchName)
    {
        var normalized = initialBranchName.Trim();
        if (normalized.Length is 0 or > 255 || normalized == "HEAD" || !IsValidBranchName(normalized.AsSpan()))
        {
            throw new ArgumentException("Initial branch name is not valid.", nameof(initialBranchName));
        }

        return normalized;
    }

    private static bool IsValidBranchName(ReadOnlySpan<char> name)
    {
        if (name[0] == '-' || name[^1] is '/' or '.' ||
            name.SequenceEqual("@") || !IsValidComponent(name[..ComponentEnd(name)]))
        {
            return false;
        }

        for (var index = 0; index < name.Length; index++)
        {
            var character = name[index];
            if (character <= ' ' || character == '' || character is '~' or '^' or ':' or '?' or '*' or '[' or '\\')
            {
                return false;
            }

            if (index > 0 &&
                (character == '.' && name[index - 1] == '.' ||
                 character == '{' && name[index - 1] == '@'))
            {
                return false;
            }

            if (character == '/')
            {
                var remaining = name[(index + 1)..];
                if (!IsValidComponent(remaining[..ComponentEnd(remaining)]))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static int ComponentEnd(ReadOnlySpan<char> name)
    {
        var slash = name.IndexOf('/');
        return slash >= 0 ? slash : name.Length;
    }

    private static bool IsValidComponent(ReadOnlySpan<char> component) =>
        component.Length > 0 &&
        component[0] != '.' &&
        !component.EndsWith(".lock", StringComparison.Ordinal);

    private static string ErrorMessage(BufferedCommandResult result, string fallback)
    {
        var error = result.StandardError.Trim();
        return error.Length > 0 ? error : fallback;
    }
}
