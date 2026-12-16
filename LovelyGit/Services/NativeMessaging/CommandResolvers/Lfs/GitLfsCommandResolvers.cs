using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using ExpressThat.LovelyGit.Services.Data.Repositorys;
using ExpressThat.LovelyGit.Services.Git.Lfs;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;

namespace ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.Lfs;

internal sealed class GetGitLfsStateCommandResolver
    : CommandResponder<GetGitLfsStateCommandArguments>
{
    private readonly KnownGitRepositorysRepository _repositories;
    private readonly NativeGitLfsStateReader _reader;

    public GetGitLfsStateCommandResolver(
        KnownGitRepositorysRepository repositories,
        NativeGitLfsStateReader reader)
    {
        _repositories = repositories;
        _reader = reader;
    }

    protected override JsonTypeInfo<GetGitLfsStateCommandArguments> ArgumentsJsonTypeInfo =>
        LfsJsonSerializerContext.Default.GetGitLfsStateCommandArguments;

    public override bool CanRespondTo(NativeCommand<JsonElement> command) =>
        command.CommandType == NativeMessageType.GetGitLfsState;

    public override async Task<CommandResponseBase> Resolve(
        NativeCommand<GetGitLfsStateCommandArguments> command)
    {
        if (command.Arguments == null || command.Arguments.RepositoryId == Guid.Empty)
        {
            return Failure(command, "RepositoryId is required.");
        }
        try
        {
            var state = await _repositories.ReadVerifiedCheckoutAsync(
                    command.Arguments.RepositoryId, paths => _reader.ReadAsync(paths, CancellationToken.None))
                .ConfigureAwait(false);
            return Success(command, state);
        }
        catch (Exception exception)
        {
            return Failure(command, exception.Message);
        }
    }

    private static CommandResponse<LfsRepositoryState> Success(
        NativeCommand<GetGitLfsStateCommandArguments> command,
        LfsRepositoryState state) => new()
        {
            CommandUniqueId = command.CommandUniqueId,
            CommandType = command.CommandType,
            IsSuccess = true,
            Result = state,
        };

    private static CommandResponseBase Failure(
        NativeCommand<GetGitLfsStateCommandArguments> command,
        string message) => new()
        {
            CommandUniqueId = command.CommandUniqueId,
            CommandType = command.CommandType,
            IsSuccess = false,
            ErrorMessage = message,
        };
}

internal sealed class ManageGitLfsCommandResolver
    : CommandResponder<ManageGitLfsCommandArguments>
{
    private readonly KnownGitRepositorysRepository _repositories;
    private readonly GitLfsCommandService _service;

    public ManageGitLfsCommandResolver(
        KnownGitRepositorysRepository repositories,
        GitLfsCommandService service)
    {
        _repositories = repositories;
        _service = service;
    }

    protected override JsonTypeInfo<ManageGitLfsCommandArguments> ArgumentsJsonTypeInfo =>
        LfsJsonSerializerContext.Default.ManageGitLfsCommandArguments;

    public override bool CanRespondTo(NativeCommand<JsonElement> command) =>
        command.CommandType == NativeMessageType.ManageGitLfs;

    public override async Task<CommandResponseBase> Resolve(
        NativeCommand<ManageGitLfsCommandArguments> command)
    {
        if (command.Arguments == null || command.Arguments.RepositoryId == Guid.Empty)
        {
            return Failure(command, "RepositoryId is required.");
        }

        try
        {
            var args = command.Arguments;
            var state = await _repositories.WithVerifiedCheckoutAsync(args.RepositoryId,
                    resolve => _service.ExecuteAsync(resolve, args.Action, args.Pattern, CancellationToken.None))
                .ConfigureAwait(false);
            return new CommandResponse<LfsRepositoryState>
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
        NativeCommand<ManageGitLfsCommandArguments> command,
        string message) => new()
        {
            CommandUniqueId = command.CommandUniqueId,
            CommandType = command.CommandType,
            IsSuccess = false,
            ErrorMessage = message,
        };
}
