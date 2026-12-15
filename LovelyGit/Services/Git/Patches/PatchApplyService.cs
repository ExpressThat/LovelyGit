using CliWrap;
using ExpressThat.LovelyGit.Services.Git.Cli;

namespace ExpressThat.LovelyGit.Services.Git.Patches;

internal sealed class PatchApplyService
{
    private readonly GitCliService _gitCliService;

    public PatchApplyService(GitCliService gitCliService)
    {
        _gitCliService = gitCliService;
    }

    public async Task ApplyAsync(
        ResolveSavedCheckout resolve,
        string patchPath,
        string? reviewId,
        bool stageChanges,
        bool reverse,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(reviewId) || reviewId.Length != 64 ||
            string.IsNullOrWhiteSpace(patchPath) || !Path.IsPathFullyQualified(patchPath))
            throw new InvalidOperationException("Choose the patch and review it before applying.");

        var checkout = await resolve(cancellationToken).ConfigureAwait(false);
        var snapshot = await PatchReview.ReadVerifiedAsync(resolve, checkout, patchPath, reviewId, cancellationToken)
            .ConfigureAwait(false);
        var arguments = BuildArguments(stageChanges, reverse);
        var errors = new PatchApplyErrorCollector();
        cancellationToken.ThrowIfCancellationRequested();
        // Git must read exactly the bytes verified above, even if the patch file is replaced.
        var apply = await _gitCliService
            .CreateCommand(arguments, checkout.WorkTreeDirectory, validateExitCode: false)
            .WithStandardInputPipe(PipeSource.FromBytes(snapshot))
            .WithStandardErrorPipe(PipeTarget.ToDelegate(errors.Add))
            .ExecuteAsync(cancellationToken)
            .ConfigureAwait(false);
        await resolve.RecheckAfterGitAsync(checkout).ConfigureAwait(false);
        if (apply.ExitCode != 0)
        {
            throw new InvalidOperationException(errors.FormatFailure());
        }
    }

    internal static IReadOnlyList<string> BuildArguments(
        bool stageChanges,
        bool reverse)
    {
        var arguments = new List<string>(4) { "apply" };
        if (stageChanges) arguments.Add("--index");
        if (reverse) arguments.Add("--reverse");
        arguments.Add("-");
        return arguments;
    }
}
