using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using ExpressThat.LovelyGit.Services.Data.Models;
using ExpressThat.LovelyGit.Services.Data.Repositorys;
using ExpressThat.LovelyGit.Services.Git.Worktrees;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;
using ExpressThat.LovelyGit.Services.Platform;

namespace ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.WorkingTree;

internal sealed class ManageWorktreeCommandResolver : CommandResponder<ManageWorktreeCommandArguments>
{
    private readonly KnownGitRepositorysRepository _repositories;
    private readonly RepositoryRevealService _reveal;
    private readonly RepositoryTerminalService _terminal;
    private readonly GitWorktreeCommandService _worktrees;

    public ManageWorktreeCommandResolver(
        KnownGitRepositorysRepository repositories,
        RepositoryRevealService reveal,
        RepositoryTerminalService terminal,
        GitWorktreeCommandService worktrees)
    {
        _repositories = repositories;
        _reveal = reveal;
        _terminal = terminal;
        _worktrees = worktrees;
    }

    protected override JsonTypeInfo<ManageWorktreeCommandArguments> ArgumentsJsonTypeInfo =>
        WorkingTreeJsonSerializerContext.Default.ManageWorktreeCommandArguments;

    public override bool CanRespondTo(NativeCommand<JsonElement> command) =>
        command.CommandType == NativeMessageType.ManageWorktree;

    public override async Task<CommandResponseBase> Resolve(
        NativeCommand<ManageWorktreeCommandArguments> command)
    {
        var arguments = command.Arguments;
        if (arguments == null || arguments.RepositoryId == Guid.Empty)
        {
            return Failure(command, "RepositoryId is required.");
        }

        try
        {
            var openedRepository = await RunAsync(arguments).ConfigureAwait(false);
            return new CommandResponse<KnownGitRepository?>
            {
                CommandUniqueId = command.CommandUniqueId,
                CommandType = command.CommandType,
                IsSuccess = true,
                Result = openedRepository,
            };
        }
        catch (Exception exception)
        {
            return Failure(command, exception.Message);
        }
    }

    private async Task<KnownGitRepository?> RunAsync(ManageWorktreeCommandArguments arguments)
    {
        switch (arguments.Action)
        {
            case WorktreeMutationAction.Open:
                var openTarget = await ValidateAsync(arguments)
                    .ConfigureAwait(false);
                return await _repositories.RegisterAsync(openTarget).ConfigureAwait(false);
            case WorktreeMutationAction.Reveal:
                await _reveal.RevealAsync(
                    await ValidateAsync(arguments)
                        .ConfigureAwait(false)).ConfigureAwait(false);
                return null;
            case WorktreeMutationAction.Terminal:
                await _terminal.OpenAsync(
                    await ValidateAsync(arguments)
                        .ConfigureAwait(false)).ConfigureAwait(false);
                return null;
            case WorktreeMutationAction.Lock:
                await _repositories.WithVerifiedCheckoutAsync(arguments.RepositoryId, resolve =>
                    _worktrees.LockAsync(resolve, arguments.WorktreePath, arguments.LockReason, CancellationToken.None))
                    .ConfigureAwait(false);
                return null;
            case WorktreeMutationAction.Unlock:
                await _repositories.WithVerifiedCheckoutAsync(arguments.RepositoryId, resolve =>
                    _worktrees.UnlockAsync(resolve, arguments.WorktreePath, CancellationToken.None))
                    .ConfigureAwait(false);
                return null;
            case WorktreeMutationAction.Remove:
                return await _repositories.WithVerifiedCheckoutAsync(arguments.RepositoryId, resolve =>
                    _repositories.RemoveWorktreeAsync(
                        arguments.WorktreePath,
                        arguments.ExpectedWorktreeId,
                        () => _worktrees.RemoveAsync(
                            resolve,
                            arguments.WorktreePath,
                            arguments.ExpectedWorktreeHead,
                            arguments.Force,
                            CancellationToken.None))).ConfigureAwait(false);
            default:
                throw new ArgumentOutOfRangeException(nameof(arguments), "Worktree action is not supported.");
        }
    }

    private Task<string> ValidateAsync(ManageWorktreeCommandArguments arguments) =>
        _repositories.ReadVerifiedCheckoutAsync(arguments.RepositoryId, paths =>
            _worktrees.ValidateExistingAsync(paths, arguments.WorktreePath, allowCurrent: true, CancellationToken.None));

    private static CommandResponseBase Failure(
        NativeCommand<ManageWorktreeCommandArguments> command,
        string message) =>
        new()
        {
            CommandUniqueId = command.CommandUniqueId,
            CommandType = command.CommandType,
            IsSuccess = false,
            ErrorMessage = message,
        };
}
