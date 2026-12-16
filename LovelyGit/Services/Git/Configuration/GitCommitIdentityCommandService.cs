using System.Net.Mail;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

namespace ExpressThat.LovelyGit.Services.Git.Configuration;

internal delegate Task EditIdentityField(
    GitRepositoryPaths paths, string file, string key, string? value, CancellationToken token);

internal sealed class GitCommitIdentityCommandService
{
    private readonly EditIdentityField _edit;
    private readonly NativeGitCommitIdentityReader _reader;

    public GitCommitIdentityCommandService(GitOperationService operations, NativeGitCommitIdentityReader reader)
        : this((paths, file, key, value, token) =>
            EditWithGitAsync(operations, paths, file, key, value, token), reader)
    {
    }

    internal GitCommitIdentityCommandService(EditIdentityField edit, NativeGitCommitIdentityReader reader)
    {
        _edit = edit;
        _reader = reader;
    }

    public Task<GitCommitIdentity> SaveAsync(
        ResolveSavedCheckout resolve, string? name, string? email, CancellationToken cancellationToken) =>
        UpdateAsync(resolve, ValidateName(name), ValidateEmail(email), cancellationToken);

    public Task<GitCommitIdentity> ClearAsync(ResolveSavedCheckout resolve, CancellationToken cancellationToken) =>
        UpdateAsync(resolve, null, null, cancellationToken);

    private async Task<GitCommitIdentity> UpdateAsync(
        ResolveSavedCheckout resolve, string? name, string? email, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var paths = await resolve(token).ConfigureAwait(false);
        var update = new GitIdentityConfigEdit(paths, resolve);
        await using (update.ConfigureAwait(false))
        {
            await update.PrepareAsync(token).ConfigureAwait(false);
            await update.SetAsync(_edit, "user.name", name, token).ConfigureAwait(false);
            await update.SetAsync(_edit, "user.email", email, token).ConfigureAwait(false);
            var preview = await _reader.ReadAsync(paths, token, update.Candidate).ConfigureAwait(false);
            if (name != null && (preview.Name != name || preview.Email != email))
            {
                throw new InvalidOperationException(
                    "Another Git setting overrides the requested identity. Review worktree, include and environment settings.");
            }
            if (name == null && preview.HasRepositoryOverride)
            {
                throw new InvalidOperationException(
                    "An included file or worktree defines this identity. Review its settings before using Git defaults.");
            }
            await update.PublishAsync(token).ConfigureAwait(false);
        }

        // A late cancellation cannot undo an already published configuration.
        await resolve.RecheckAfterGitAsync(paths).ConfigureAwait(false);
        GitCommitIdentity current;
        try
        {
            current = await _reader.ReadAsync(paths, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
        {
            throw new InvalidOperationException(
                "The identity was updated, but its settings could not be read. Refresh before retrying.", error);
        }
        await resolve.RecheckAfterGitAsync(paths).ConfigureAwait(false);
        if (name == null ? current.HasRepositoryOverride : current.Name != name || current.Email != email)
            throw new InvalidOperationException("The effective identity changed after saving. Refresh before committing.");
        return current;
    }

    private static async Task EditWithGitAsync(GitOperationService operations, GitRepositoryPaths paths,
        string file, string key, string? value, CancellationToken token)
    {
        var arguments = new List<string>(11)
        {
            "--git-dir", paths.WorktreeGitDirectory, "--work-tree", paths.WorkTreeDirectory,
            "config", "--file", file, "--no-includes", value == null ? "--unset-all" : "--replace-all", key,
        };
        if (value != null) arguments.Add(value);
        var result = await operations.ExecuteBufferedAsync(
            value == null ? "Clear commit identity" : "Save commit identity",
            arguments, paths.WorkTreeDirectory, "Review the repository-local Git configuration and try again.",
            token).ConfigureAwait(false);
        if (!result.IsSuccess && !(value == null && result.ExitCode == 5))
            throw new GitOperationException(result);
    }

    private static string ValidateName(string? value)
    {
        var name = value?.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Enter the name to record on commits.", nameof(value));
        }

        if (name.Contains('\n') || name.Contains('\r'))
        {
            throw new ArgumentException("The commit name cannot contain a line break.", nameof(value));
        }

        if (name.AsSpan().ContainsAny('<', '>', '\0'))
            throw new ArgumentException("The commit name cannot contain angle brackets or NUL.", nameof(value));
        return name;
    }

    private static string ValidateEmail(string? value)
    {
        var email = value?.Trim();
        if (string.IsNullOrWhiteSpace(email))
        {
            throw new ArgumentException("Enter the email to record on commits.", nameof(value));
        }

        try
        {
            if (email.AsSpan().ContainsAny('\r', '\n', '\0')) throw new FormatException();
            var parsed = new MailAddress(email);
            if (!parsed.Address.Equals(email, StringComparison.OrdinalIgnoreCase))
            {
                throw new FormatException();
            }
        }
        catch (FormatException)
        {
            throw new ArgumentException("Enter a valid commit email address.", nameof(value));
        }

        return email;
    }
}
