using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using ExpressThat.LovelyGit.Services.Data.Repositorys;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;
using ExpressThat.LovelyGit.Services.TypeGeneration;

namespace ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.KnownRepository;

[TypeSharp]
public record CheckRepositoryAvailabilityArguments
{
    public Guid KnownRepositoryId { get; set; }
}

internal sealed class CheckRepositoryAvailabilityCommandResolver(
    KnownGitRepositorysRepository repositories,
    WorkingTreeWatcherService? watcher = null)
    : CommandResponder<CheckRepositoryAvailabilityArguments>
{
    protected override JsonTypeInfo<CheckRepositoryAvailabilityArguments> ArgumentsJsonTypeInfo =>
        KnownRepositoriesJsonSerializerContext.Default.CheckRepositoryAvailabilityArguments;

    public override bool CanRespondTo(NativeCommand<JsonElement> command) =>
        command.CommandType == NativeMessageType.CheckRepositoryAvailability;

    public override async Task<CommandResponseBase> Resolve(NativeCommand<CheckRepositoryAvailabilityArguments> command)
    {
        if (command.Arguments is not { KnownRepositoryId: var id } || id == Guid.Empty)
        {
            return Failure("KnownRepositoryId is required.");
        }

        var repository = await repositories.TryFindByIdAsync(id).ConfigureAwait(false);
        if (repository == null)
        {
            return Failure(KnownGitRepositorysRepository.MissingRepositoryMessage);
        }

        var error = await RepositoryRootCheck.GetErrorAsync(repository.Path).ConfigureAwait(false);
        if (watcher != null && repository.Path is { } path)
        {
            try
            {
                await watcher.UpdateAvailabilityAsync(id, path, error == null).ConfigureAwait(false);
            }
            catch (Exception failure)
            {
                System.Diagnostics.Trace.TraceWarning("Could not update file monitoring: {0}", failure);
            }
        }
        if (error != null) return Failure(error);

        return new CommandResponse<EmptyCommandArguments>
        {
            CommandUniqueId = command.CommandUniqueId,
            CommandType = command.CommandType,
            IsSuccess = true,
            Result = new EmptyCommandArguments(),
        };

        CommandResponseBase Failure(string reason) => new()
        {
            CommandUniqueId = command.CommandUniqueId,
            CommandType = command.CommandType,
            IsSuccess = false,
            ErrorMessage = reason,
        };
    }
}
