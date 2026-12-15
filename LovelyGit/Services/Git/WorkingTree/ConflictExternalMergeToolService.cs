using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Operations;

namespace ExpressThat.LovelyGit.Services.Git.WorkingTree;

internal sealed class ConflictExternalMergeToolService
{
    private readonly IConflictMergeToolRunner _runner;
    private readonly WorkingTreeIndexService _index;

    public ConflictExternalMergeToolService(GitCliService git)
        : this(new GitConflictMergeToolRunner(git), git)
    {
    }

    internal ConflictExternalMergeToolService(IConflictMergeToolRunner runner, GitCliService? git = null)
    {
        _runner = runner;
        _index = new WorkingTreeIndexService(git ?? new GitCliService());
    }

    public async Task OpenAsync(ResolveSavedCheckout resolve, string path, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        path = WorkingTreePath.NormalizeRelative(path);
        var paths = await resolve(token).ConfigureAwait(false);
        var format = await GitRepositoryDiscovery.ReadObjectFormatAsync(paths.GitDirectory, token).ConfigureAwait(false);
        var operation = await GitOperationReview.ReadAsync(paths, token).ConfigureAwait(false);
        using var snapshot = await ConflictToolSnapshot.CreateAsync(paths, path, token).ConfigureAwait(false);
        var target = ConflictResultWriter.ResolveFile(snapshot.WorkTreeDirectory, path);
        var entries = await ConflictResolutionService.ReadConflictEntriesAsync(snapshot.IndexDirectory, format, path, token)
            .ConfigureAwait(false);
        var fingerprint = await ConflictResolutionService.ConflictFingerprintAsync(target, entries, token)
            .ConfigureAwait(false);
        var writer = new ConflictResultWriter(resolve, paths, path, format, fingerprint, _index);
        await writer.VerifyAsync(entries, token).ConfigureAwait(false);
        await resolve.RecheckAsync(paths, token).ConfigureAwait(false);
        var result = await _runner.RunAsync(snapshot, paths.WorktreeGitDirectory, path, token).ConfigureAwait(false);
        if (result.ExitCode != 0)
            throw new InvalidOperationException(BuildFailureMessage(result.StandardError, result.StandardOutput));

        ConflictResultWriter.ResolveFile(snapshot.WorkTreeDirectory, path);
        await ValidateResultAsync(snapshot, format, path, target, token).ConfigureAwait(false);
        var deleted = !File.Exists(target);
        try
        {
            await resolve.RecheckAsync(paths, token).ConfigureAwait(false);
            var current = await GitOperationReview.ReadAsync(paths, token).ConfigureAwait(false);
            if (current != operation)
                throw new InvalidOperationException("The Git operation changed while the merge tool was open.");
            await writer.ApplyAsync(deleted ? null : (file, ct) => ConflictToolSnapshot.CopyAsync(target, file, ct),
                token).ConfigureAwait(false);
        }
        catch (Exception error) when (!deleted && error is not OperationCanceledException)
        {
            // A successful merge may represent hours of work. Keep the output
            // away from either checkout if we cannot safely publish it.
            var recovery = snapshot.PreserveResult(target);
            throw new InvalidOperationException($"{error.Message} Merge result saved separately at {recovery}", error);
        }
    }

    private static async Task ValidateResultAsync(
        ConflictToolSnapshot snapshot, GitObjectFormat format, string path, string target, CancellationToken token)
    {
        if (!File.Exists(snapshot.IndexPath))
            throw new InvalidOperationException("The external merge tool did not return a Git index.");
        var entries = await new GitIndexReader().ReadEntriesForPathAsync(snapshot.IndexDirectory, format, path, token)
            .ConfigureAwait(false);
        if (entries.Any(entry => entry.Stage != 0))
            throw new InvalidOperationException(
                "The external merge tool closed, but Git still reports this file as unmerged.");
        if (File.Exists(target) != (entries.Count == 1))
            throw new InvalidOperationException("The merge result and the staged file do not match.");
        if (await ContainsMarkersAsync(target, token).ConfigureAwait(false))
            throw new InvalidOperationException(
                "The external merge tool closed, but the result still contains conflict markers.");
    }

    private static string BuildFailureMessage(string standardError, string standardOutput)
    {
        var detail = standardError.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .Concat(standardOutput.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
            .LastOrDefault();
        return string.IsNullOrWhiteSpace(detail)
            ? "The configured external merge tool could not resolve this conflict."
            : $"The external merge tool failed: {detail.Trim()}";
    }

    internal static async Task<bool> ContainsMarkersAsync(string path, CancellationToken cancellationToken)
    {
        if (!File.Exists(path)) return false;
        using var reader = File.OpenText(path);
        var buffer = new char[8192];
        var prefix = 0;
        var marker = '\0';
        // A binary result or a single very long line must not require a full
        // string allocation. Keep just the marker prefix across buffer reads.
        int count;
        while ((count = await reader.ReadAsync(buffer.AsMemory(), cancellationToken).ConfigureAwait(false)) > 0)
        {
            for (var i = 0; i < count; i++)
            {
                var current = buffer[i];
                if (current == '\n')
                {
                    prefix = 0;
                    continue;
                }
                if (prefix < 0) continue;
                if (prefix == 0) marker = current;
                if (marker is not ('<' or '>') || current != marker)
                    prefix = -1;
                else if (++prefix == 7)
                    return true;
            }
        }
        return false;
    }
}
