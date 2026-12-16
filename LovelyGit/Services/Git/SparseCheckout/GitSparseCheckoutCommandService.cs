using CliWrap;
using CliWrap.Buffered;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using System.Text;

namespace ExpressThat.LovelyGit.Services.Git.SparseCheckout;

internal sealed partial class GitSparseCheckoutCommandService
{
    internal delegate Task InspectIgnored(GitRepositoryPaths paths, string selection, CancellationToken token);
    internal delegate Task Apply(GitRepositoryPaths paths, string[] arguments, string? input, CancellationToken token);
    private readonly NativeSparseCheckoutReader _reader;
    private readonly InspectIgnored _inspect;
    private readonly Apply _apply;

    public GitSparseCheckoutCommandService(GitCliService git, NativeSparseCheckoutReader reader)
        : this(reader,
            (paths, selection, token) => SparseIgnoredFiles.CheckAsync(git, paths, selection, token),
            (paths, arguments, input, token) => ExecuteGitAsync(git, paths, arguments, input, token))
    {
    }

    internal GitSparseCheckoutCommandService(NativeSparseCheckoutReader reader, InspectIgnored inspect, Apply apply)
    {
        _reader = reader;
        _inspect = inspect;
        _apply = apply;
    }

    public async Task<SparseCheckoutState> ExecuteAsync(
        ResolveSavedCheckout resolve,
        SparseCheckoutAction action,
        bool coneMode,
        string? patternText,
        CancellationToken cancellationToken,
        Func<IDisposable>? suppress = null)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var arguments = BuildArguments(action, coneMode);
        var input = action == SparseCheckoutAction.Set ? NormalizePatternText(patternText, coneMode) : null;
        var paths = await resolve(cancellationToken).ConfigureAwait(false);
        if (input != null && coneMode)
            await _inspect(paths, input, cancellationToken).ConfigureAwait(false);
        using (suppress?.Invoke())
        {
            await resolve.RecheckAsync(paths, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            await _apply(paths, arguments, input, cancellationToken).ConfigureAwait(false);
        }

        await resolve.RecheckAfterGitAsync(paths).ConfigureAwait(false);
        SparseCheckoutState state;
        try
        {
            state = await _reader.ReadAsync(paths, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException
            or NotSupportedException or ArgumentException or InvalidOperationException)
        {
            throw new InvalidOperationException(
                "Git finished, but the sparse checkout could not be read. Refresh before retrying. " +
                error.Message, error);
        }
        await resolve.RecheckAfterGitAsync(paths).ConfigureAwait(false);
        if (state.Enabled != (action == SparseCheckoutAction.Set) || (state.Enabled && state.ConeMode != coneMode))
            throw new InvalidOperationException(
                "Git finished, but the sparse checkout mode differs from the request. Refresh before retrying.");
        return state;
    }

    private static async Task ExecuteGitAsync(GitCliService git, GitRepositoryPaths paths, string[] arguments,
        string? input, CancellationToken token)
    {
        var command = git.CreateCommand(
            ["--git-dir", paths.WorktreeGitDirectory, "--work-tree", paths.WorkTreeDirectory, .. arguments],
            paths.WorkTreeDirectory, false);
        if (input != null)
            command = command.WithStandardInputPipe(PipeSource.FromString(input, Encoding.UTF8));
        var result = await command.ExecuteBufferedAsync(token).ConfigureAwait(false);
        if (result.ExitCode == 0) return;
        var error = result.StandardError.Trim();
        if (error.Length == 0) error = result.StandardOutput.Trim();
        throw new InvalidOperationException(
            error.Length == 0 ? "Sparse checkout could not complete the operation." : error);
    }
}
