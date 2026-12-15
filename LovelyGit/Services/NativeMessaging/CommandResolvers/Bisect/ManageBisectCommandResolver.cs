using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using ExpressThat.LovelyGit.Services.Data.Repositorys;
using ExpressThat.LovelyGit.Services.Git.Bisect;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;

namespace ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.Bisect;

internal sealed class ManageBisectCommandResolver
    : CommandResponder<ManageBisectCommandArguments>
{
    private readonly KnownGitRepositorysRepository _knownRepositories;
    private readonly GitBisectCommandService _service;

    public ManageBisectCommandResolver(
        KnownGitRepositorysRepository knownRepositories,
        GitBisectCommandService service)
    {
        _knownRepositories = knownRepositories;
        _service = service;
    }

    protected override JsonTypeInfo<ManageBisectCommandArguments> ArgumentsJsonTypeInfo =>
        BisectJsonSerializerContext.Default.ManageBisectCommandArguments;

    public override bool CanRespondTo(NativeCommand<JsonElement> command) =>
        command.CommandType == NativeMessageType.ManageBisect;

    public override async Task<CommandResponseBase> Resolve(
        NativeCommand<ManageBisectCommandArguments> command)
    {
        if (command.Arguments == null || command.Arguments.RepositoryId == Guid.Empty)
        {
            return Failure(command, "RepositoryId is required.");
        }

        try
        {
            var args = command.Arguments;
            var state = await _knownRepositories.WithVerifiedCheckoutAsync(args.RepositoryId,
                resolve => _service.ExecuteAsync(
                    resolve, args.Action, args.GoodCommit, CancellationToken.None, args.ExpectedStateId))
                .ConfigureAwait(false);
            return new CommandResponse<GitBisectState>
            {
                CommandUniqueId = command.CommandUniqueId,
                CommandType = command.CommandType,
                IsSuccess = true,
                Result = state,
            };
        }
        catch (Exception exception)
        {
            return Failure(command, exception.Message);
        }
    }

    private static CommandResponseBase Failure(
        NativeCommand<ManageBisectCommandArguments> command,
        string message) =>
        new()
        {
            CommandUniqueId = command.CommandUniqueId,
            CommandType = command.CommandType,
            IsSuccess = false,
            ErrorMessage = message,
        };
}
