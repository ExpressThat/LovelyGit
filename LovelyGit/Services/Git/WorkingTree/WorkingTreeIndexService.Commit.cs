using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Refs;

namespace ExpressThat.LovelyGit.Services.Git.WorkingTree;

internal sealed partial class WorkingTreeIndexService
{
    public async Task CommitStagedChangesAsync(
        string repositoryPath,
        string title,
        string body,
        bool amend,
        bool sign,
        CancellationToken cancellationToken,
        string? expectedHeadHash = null)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var trimmedTitle = title.Trim();
        if (trimmedTitle.Length == 0)
        {
            throw new InvalidOperationException("Commit title is required.");
        }

        GitObjectId expected = default;
        if (amend && !GitObjectId.TryParse(expectedHeadHash, out expected))
        {
            throw new InvalidOperationException("Load a valid commit preview before amending.");
        }

        var repositoryPaths = await GitRepositoryDiscovery
            .ResolveRepositoryPathsAsync(repositoryPath, cancellationToken)
            .ConfigureAwait(false);
        if (amend)
        {
            var format = await GitRepositoryDiscovery
                .ReadObjectFormatAsync(repositoryPaths.GitDirectory, cancellationToken)
                .ConfigureAwait(false);
            var current = await GitHeadReader.ResolveAsync(
                repositoryPaths.WorktreeGitDirectory, repositoryPaths.GitDirectory, format, cancellationToken)
                .ConfigureAwait(false);
            if (current != expected)
            {
                throw new InvalidOperationException(
                    "HEAD changed since you opened the preview. Turn Amend off and on to review the latest commit.");
            }
        }

        var arguments = BuildCommitArguments(trimmedTitle, body.Trim(), amend, sign);
        var result = await _gitCliService
            .ExecuteBufferedAsync(
                arguments,
                repositoryPaths.WorkTreeDirectory,
                validateExitCode: false,
                cancellationToken)
            .ConfigureAwait(false);
        if (result.ExitCode == 0)
        {
            _maintenanceScheduler?.Schedule(repositoryPaths.WorkTreeDirectory);
            return;
        }

        var message = FirstNonEmptyLine(result.StandardError)
            ?? FirstNonEmptyLine(result.StandardOutput)
            ?? "Git could not create the commit.";
        throw new InvalidOperationException(sign
            ? $"Git could not sign the commit. {message} Configure user.signingKey and gpg.format, then try again."
            : message);
    }

    internal static string[] BuildCommitArguments(string title, string body, bool amend, bool sign)
    {
        var arguments = new List<string>(amend ? 11 : 9)
        {
            "-c",
            "maintenance.auto=false",
            "commit",
            "--quiet",
        };
        if (amend)
        {
            arguments.Add("--amend");
            arguments.Add("--allow-empty");
        }
        if (sign)
        {
            arguments.Add("--gpg-sign");
        }

        arguments.Add("-m");
        arguments.Add(title);
        if (body.Length > 0)
        {
            arguments.Add("-m");
            arguments.Add(body);
        }

        return arguments.ToArray();
    }
}
