using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using ExpressThat.LovelyGit.Services.Data.Repositorys;
using ExpressThat.LovelyGit.Services.Git.Bisect;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;

namespace ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.Bisect;

internal sealed class GetBisectStateCommandResolver
    : CommandResponder<GetBisectStateCommandArguments>
{
    private readonly KnownGitRepositorysRepository _knownRepositories;
    private readonly NativeGitBisectStateReader _reader;

    public GetBisectStateCommandResolver(
        KnownGitRepositorysRepository knownRepositories,
        NativeGitBisectStateReader reader)
    {
        _knownRepositories = knownRepositories;
        _reader = reader;
    }

    protected override JsonTypeInfo<GetBisectStateCommandArguments> ArgumentsJsonTypeInfo =>
        BisectJsonSerializerContext.Default.GetBisectStateCommandArguments;

    public override bool CanRespondTo(NativeCommand<JsonElement> command) =>
        command.CommandType == NativeMessageType.GetBisectState;

    public override async Task<CommandResponseBase> Resolve(
        NativeCommand<GetBisectStateCommandArguments> command)
    {
        if (command.Arguments == null || command.Arguments.RepositoryId == Guid.Empty)
        {
            return Failure(command, "RepositoryId is required.");
        }

        try
        {
            var state = await _knownRepositories.ReadVerifiedCheckoutAsync(command.Arguments.RepositoryId,
                paths => _reader.ReadAsync(paths, CancellationToken.None)).ConfigureAwait(false);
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
        NativeCommand<GetBisectStateCommandArguments> command,
        string message) =>
        new()
        {
            CommandUniqueId = command.CommandUniqueId,
            CommandType = command.CommandType,
            IsSuccess = false,
            ErrorMessage = message,
        };
}
