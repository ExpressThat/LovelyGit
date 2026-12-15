using System.Diagnostics;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Operations;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.Rebase;

namespace ExpressThat.LovelyGit.Services.Git.Rebase;

internal sealed class GitInteractiveRebaseService
{
    private const string RecoveryHint =
        "Resolve and stage rebase conflicts, then continue or abort the rebase.";
    private readonly GitOperationService _operations;
    private readonly Func<string, string> _sequenceEditorCommandFactory;

    public GitInteractiveRebaseService(GitOperationService operations)
        : this(operations, InteractiveRebaseSequenceEditor.CreateCommand)
    {
    }

    internal GitInteractiveRebaseService(
        GitOperationService operations,
        Func<string, string> sequenceEditorCommandFactory)
    {
        _operations = operations;
        _sequenceEditorCommandFactory = sequenceEditorCommandFactory;
    }

    public async Task<GitRepositoryOperationOutcome> StartAsync(
        ResolveSavedCheckout resolve,
        string baseCommitHash,
        IReadOnlyList<InteractiveRebasePlanItem> plan,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var paths = await resolve(cancellationToken).ConfigureAwait(false);
        var git = paths.WorktreeGitDirectory;
        RequireIdle(git);
        var current = await NativeInteractiveRebasePlanReader.ReadAsync(
            paths, baseCommitHash, cancellationToken).ConfigureAwait(false);
        InteractiveRebasePlanValidator.Validate(current, plan);
        await resolve.RecheckAsync(paths, cancellationToken).ConfigureAwait(false);
        var workingDirectory = InteractiveRebaseWorkspace.Create(git, plan);
        GitOperationResult result;
        try
        {
            var todoPath = await InteractiveRebaseTodoWriter.WriteAsync(
                workingDirectory, current, plan, cancellationToken).ConfigureAwait(false);
            var editor = _sequenceEditorCommandFactory(todoPath);
            await resolve.RecheckAsync(paths, cancellationToken).ConfigureAwait(false);
            RequireIdle(git);
            result = await _operations.ExecuteBufferedWithEnvironmentAsync(
                "Interactive rebase",
                ["rebase", "-i", "--", current.BaseCommitHash],
                paths.WorkTreeDirectory,
                RecoveryHint,
                new Dictionary<string, string?>
                {
                    ["GIT_SEQUENCE_EDITOR"] = editor,
                    ["GIT_EDITOR"] = "true",
                },
                cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            // Never clean a replacement checkout, including on cancellation.
            await resolve.RecheckAsync(paths, CancellationToken.None).ConfigureAwait(false);
            Cleanup(git, workingDirectory);
            throw;
        }

        await resolve.RecheckAfterGitAsync(paths).ConfigureAwait(false);
        if (GitRepositoryOperationStateReader.Read(git) == GitRepositoryOperationKind.Rebase)
        {
            return new GitRepositoryOperationOutcome(
                false,
                GitRepositoryOperationKind.Rebase,
                result.IsSuccess
                    ? "Interactive rebase paused. Continue when the current step is ready."
                    : new GitOperationException(result).Message);
        }

        Cleanup(git, workingDirectory);
        if (!result.IsSuccess) throw new GitOperationException(result);
        return new GitRepositoryOperationOutcome(true, null, null);
    }

    private static void RequireIdle(string git)
    {
        if (GitRepositoryOperationStateReader.Read(git) is { } active)
            throw new InvalidOperationException($"A {active.ToString().ToLowerInvariant()} is already in progress.");
    }

    public static void Cleanup(string git, string? workingDirectory = null)
    {
        if (GitRepositoryOperationStateReader.Read(git) == GitRepositoryOperationKind.Rebase) return;
        try
        {
            InteractiveRebaseWorkspace.Cleanup(git, workingDirectory);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // Git has already returned. A locked plan must not mask the result
            // and encourage the caller to repeat a potentially destructive edit.
            Trace.TraceWarning("Could not remove temporary interactive rebase files: {0}", error);
        }
    }
}
