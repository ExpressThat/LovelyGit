using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.TypeGeneration;
using System.Text.Json.Serialization;

namespace ExpressThat.LovelyGit.Services.Git.Submodules;

// A null result denotes success. A failure carries Git's diagnostic, which can be empty.
internal delegate Task<string?> RunSubmoduleCommand(
    IReadOnlyList<string> arguments, string parent, CancellationToken token);

internal sealed class SubmoduleCommandService
{
    private readonly GitCliService _gitCliService;
    private readonly RunSubmoduleCommand _run;

    public SubmoduleCommandService(GitCliService gitCliService)
    {
        _gitCliService = gitCliService;
        _run = RunAsync;
    }

    internal SubmoduleCommandService(GitCliService git, RunSubmoduleCommand run) : this(git)
    {
        _run = run;
    }

    private async Task<string?> RunAsync(IReadOnlyList<string> arguments, string parent, CancellationToken token)
    {
        var result = await _gitCliService.ExecuteBufferedAsync(arguments, parent, false, token)
            .ConfigureAwait(false);
        return result.ExitCode == 0 ? null : result.StandardError.Trim();
    }

    public async Task ExecuteAsync(
        ResolveSavedCheckout resolve,
        string submodulePath,
        SubmoduleAction action,
        CancellationToken cancellationToken,
        string? expectedReviewId = null)
    {
        cancellationToken.ThrowIfCancellationRequested();
        submodulePath = SubmoduleSelection.Normalize(submodulePath);
        var arguments = BuildArguments(action, submodulePath);
        var paths = await resolve(cancellationToken).ConfigureAwait(false);
        var selected = await SubmoduleSelection.ReadAsync(paths, submodulePath, cancellationToken).ConfigureAwait(false);
        SubmoduleDeinitialization? child = null;
        if (action == SubmoduleAction.Deinitialize)
        {
            await resolve.RecheckAsync(paths, cancellationToken).ConfigureAwait(false);
            child = await SubmoduleDeinitialization.VerifyAsync(
                paths, selected, expectedReviewId, cancellationToken).ConfigureAwait(false);
            await child.Value.RequireCleanAsync(_gitCliService, selected, cancellationToken).ConfigureAwait(false);
        }

        await resolve.RecheckAsync(paths, cancellationToken).ConfigureAwait(false);
        var current = await SubmoduleSelection.ReadAsync(paths, submodulePath, cancellationToken).ConfigureAwait(false);
        if (selected != current ||
            (child.HasValue && child != await SubmoduleDeinitialization.VerifyAsync(
                paths, current, expectedReviewId, cancellationToken)
                .ConfigureAwait(false)))
            throw new InvalidOperationException("The submodule changed. Refresh and review the selected checkout.");
        cancellationToken.ThrowIfCancellationRequested();
        var message = await _run(arguments, paths.WorkTreeDirectory, cancellationToken).ConfigureAwait(false);
        if (message != null)
        {
            if (child.HasValue)
            {
                // Git can suggest forcing the removal, which discards untracked content.
                var recovery = message.Contains(".gitmodules", StringComparison.Ordinal)
                    ? "Review local edits to .gitmodules before retrying."
                    : "Check the submodule folder and save any local files before retrying.";
                throw new InvalidOperationException($"Git could not deinitialize the submodule. {recovery}");
            }
            throw new InvalidOperationException(
                string.IsNullOrEmpty(message) ? "Git could not update this submodule." : message);
        }
        await resolve.RecheckAfterGitAsync(paths).ConfigureAwait(false);
        if (child.HasValue)
        {
            var folder = SubmoduleSelection.ResolveFolder(paths.WorkTreeDirectory, submodulePath);
            if (File.Exists(folder) || (Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder).Any()))
                throw new InvalidOperationException(
                    "Git ran deinitialization, but files remain. Inspect the submodule folder and refresh its state.");
        }
    }

    internal static IReadOnlyList<string> BuildArguments(SubmoduleAction action, string path) =>
        action switch
        {
            SubmoduleAction.Initialize =>
                ["--literal-pathspecs", "submodule", "update", "--init", "--recursive", "--", path],
            SubmoduleAction.Update =>
                ["--literal-pathspecs", "submodule", "update", "--recursive", "--", path],
            SubmoduleAction.Synchronize =>
                ["--literal-pathspecs", "submodule", "sync", "--recursive", "--", path],
            SubmoduleAction.Deinitialize =>
                ["--literal-pathspecs", "submodule", "deinit", "--", path],
            _ => throw new ArgumentOutOfRangeException(nameof(action)),
        };
}

[TypeSharp]
[Union]
[JsonConverter(typeof(JsonStringEnumConverter<SubmoduleAction>))]
public enum SubmoduleAction
{
    Initialize,
    Update,
    Synchronize,
    Deinitialize,
}
