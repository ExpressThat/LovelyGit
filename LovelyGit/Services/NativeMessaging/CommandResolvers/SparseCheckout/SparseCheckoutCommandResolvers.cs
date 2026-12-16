using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using ExpressThat.LovelyGit.Services.Data.Repositorys;
using ExpressThat.LovelyGit.Services.Git.SparseCheckout;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;

namespace ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.SparseCheckout;

internal sealed class GetSparseCheckoutStateCommandResolver(
    KnownGitRepositorysRepository knownRepositories,
    NativeSparseCheckoutReader reader)
    : CommandResponder<GetSparseCheckoutStateCommandArguments>
{
    protected override JsonTypeInfo<GetSparseCheckoutStateCommandArguments> ArgumentsJsonTypeInfo =>
        SparseCheckoutJsonSerializerContext.Default.GetSparseCheckoutStateCommandArguments;

    public override bool CanRespondTo(NativeCommand<JsonElement> command) =>
        command.CommandType == NativeMessageType.GetSparseCheckoutState;

    public override async Task<CommandResponseBase> Resolve(
        NativeCommand<GetSparseCheckoutStateCommandArguments> command)
    {
        if (command.Arguments == null || command.Arguments.RepositoryId == Guid.Empty)
            return Failure(command, "RepositoryId is required.");
        try
        {
            var state = await knownRepositories.ReadVerifiedCheckoutAsync(command.Arguments.RepositoryId,
                paths => reader.ReadAsync(paths, CancellationToken.None)).ConfigureAwait(false);
            return Success(command, state);
        }
        catch (Exception exception)
        {
            return Failure(command, exception.Message);
        }
    }

    internal static CommandResponseBase Success<TArguments>(
        NativeCommand<TArguments> command,
        SparseCheckoutState state) =>
        new CommandResponse<SparseCheckoutState>
        {
            CommandUniqueId = command.CommandUniqueId,
            CommandType = command.CommandType,
            IsSuccess = true,
            Result = SparseCheckoutPayloadCompactor.CompactIfUseful(state),
        };

    internal static CommandResponseBase Failure<TArguments>(
        NativeCommand<TArguments> command,
        string message) =>
        new()
        {
            CommandUniqueId = command.CommandUniqueId,
            CommandType = command.CommandType,
            IsSuccess = false,
            ErrorMessage = message,
        };
}

internal sealed class ManageSparseCheckoutCommandResolver(
    KnownGitRepositorysRepository knownRepositories,
    GitSparseCheckoutCommandService commandService,
    WorkingTreeWatcherSuppressionCoordinator watcherSuppression)
    : CommandResponder<ManageSparseCheckoutCommandArguments>
{
    protected override JsonTypeInfo<ManageSparseCheckoutCommandArguments> ArgumentsJsonTypeInfo =>
        SparseCheckoutJsonSerializerContext.Default.ManageSparseCheckoutCommandArguments;

    public override bool CanRespondTo(NativeCommand<JsonElement> command) =>
        command.CommandType == NativeMessageType.ManageSparseCheckout;

    public override async Task<CommandResponseBase> Resolve(
        NativeCommand<ManageSparseCheckoutCommandArguments> command)
    {
        var args = command.Arguments;
        if (args == null || args.RepositoryId == Guid.Empty)
        {
            return GetSparseCheckoutStateCommandResolver.Failure(command, "RepositoryId is required.");
        }

        try
        {
            var state = await knownRepositories.WithVerifiedCheckoutAsync(args.RepositoryId,
                resolve => commandService.ExecuteAsync(resolve, args.Action, args.ConeMode,
                    SparseCheckoutPayloadCompactor.ExpandRequest(args.PatternText, args.PatternTextGzipBase64),
                    CancellationToken.None, () => watcherSuppression.Suppress(args.RepositoryId)))
                .ConfigureAwait(false);
            return GetSparseCheckoutStateCommandResolver.Success(command, state);
        }
        catch (Exception exception)
        {
            return GetSparseCheckoutStateCommandResolver.Failure(command, exception.Message);
        }
    }
}
