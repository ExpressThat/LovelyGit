using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

namespace ExpressThat.LovelyGit.Services.Git.CommitGraph;

// Keep the resolved worktree and its verification callback together. Background
// builds can still run directly against a path without opening the saved list.
internal readonly struct CommitDetailsSource
{
    private readonly GitRepositoryPaths? _paths;
    private readonly ResolveSavedCheckout? _resolve;

    public string Path { get; }

    public CommitDetailsSource(string path) => Path = path;

    private CommitDetailsSource(GitRepositoryPaths paths, ResolveSavedCheckout resolve)
    {
        Path = paths.WorkTreeDirectory;
        _paths = paths;
        _resolve = resolve;
    }

    public static async ValueTask<CommitDetailsSource> OpenSavedAsync(
        ResolveSavedCheckout resolve, CancellationToken token) =>
        new(await resolve(token).ConfigureAwait(false), resolve);

    public Task<LovelyGitRepository> OpenObjectsAsync(CancellationToken token) =>
        _paths == null
            ? LovelyGitRepository.OpenObjectDatabaseAsync(Path, token)
            : LovelyGitRepository.OpenObjectDatabaseAsync(_paths, token);

    public ValueTask VerifyAsync(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        return _resolve == null ? ValueTask.CompletedTask : _resolve.RecheckAsync(_paths!, token);
    }
}
