using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Refs;

namespace ExpressThat.LovelyGit.Services.Git.WorkingTree;

internal sealed partial class WorkingTreeIndexService
{
    public async Task CommitStagedChangesAsync(
        ResolveSavedCheckout resolve,
        string title,
        string body,
        bool amend,
        bool sign,
        CancellationToken cancellationToken,
        string? expectedHeadHash = null,
        string? expectedHeadReference = null)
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

        var arguments = BuildCommitArguments(trimmedTitle, body.Trim(), amend, sign);
        var repositoryPaths = await resolve(cancellationToken).ConfigureAwait(false);
        if (amend)
        {
            var format = await GitRepositoryDiscovery
                .ReadObjectFormatAsync(repositoryPaths.GitDirectory, cancellationToken)
                .ConfigureAwait(false);
            await resolve.RecheckAsync(repositoryPaths, cancellationToken).ConfigureAwait(false);
            var current = await GitHeadReader.ReadAsync(
                repositoryPaths.WorktreeGitDirectory, repositoryPaths.GitDirectory, format, cancellationToken,
                forCommitEdit: true)
                .ConfigureAwait(false);
            if (current.Target != expected)
            {
                throw new InvalidOperationException(
                    "HEAD changed since you opened the preview. Turn Amend off and on to review the latest commit.");
            }
            if (current.ReviewReference != expectedHeadReference)
                throw new InvalidOperationException(
                    "The branch changed. Turn Amend off and on to review the current branch before amending.");
        }

        var result = await _gitCliService
            .ExecuteBufferedAsync(
                arguments,
                repositoryPaths.WorkTreeDirectory,
                validateExitCode: false,
                cancellationToken)
            .ConfigureAwait(false);
        if (result.ExitCode == 0)
        {
            // Git has committed. A background task cannot change that outcome.
            try
            {
                _maintenanceScheduler?.Schedule(repositoryPaths, resolve);
            }
            catch (Exception error)
            {
                System.Diagnostics.Trace.TraceWarning("Could not queue post-commit maintenance: {0}", error);
            }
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
