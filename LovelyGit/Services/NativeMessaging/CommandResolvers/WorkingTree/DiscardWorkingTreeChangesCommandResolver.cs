using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using ExpressThat.LovelyGit.Services.Data.Repositorys;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;

namespace ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.WorkingTree;

internal sealed class DiscardWorkingTreeChangesCommandResolver
    : CommandResponder<DiscardWorkingTreeChangesCommandArguments>
{
    private readonly KnownGitRepositorysRepository _knownRepositories;
    private readonly WorkingTreeIndexService _workingTreeIndexService;

    protected override JsonTypeInfo<DiscardWorkingTreeChangesCommandArguments> ArgumentsJsonTypeInfo =>
        WorkingTreeJsonSerializerContext.Default.DiscardWorkingTreeChangesCommandArguments;

    public DiscardWorkingTreeChangesCommandResolver(
        KnownGitRepositorysRepository knownRepositories,
        WorkingTreeIndexService workingTreeIndexService)
    {
        _knownRepositories = knownRepositories;
        _workingTreeIndexService = workingTreeIndexService;
    }

    public override bool CanRespondTo(NativeCommand<JsonElement> command)
    {
        return command.CommandType is NativeMessageType.DiscardWorkingTreeChanges or NativeMessageType.ReviewWorkingTreeDiscard;
    }

    public override async Task<CommandResponseBase> Resolve(
        NativeCommand<DiscardWorkingTreeChangesCommandArguments> command)
    {
        if (command.Arguments == null || command.Arguments.RepositoryId == Guid.Empty)
        {
            return Failure(command, "RepositoryId is required.");
        }

        try
        {
            var repository = await _knownRepositories.FindByIdAsync(command.Arguments.RepositoryId);
            if (string.IsNullOrWhiteSpace(repository.Path)) return Failure(command, "Known repository not found.");
            if (command.CommandType == NativeMessageType.ReviewWorkingTreeDiscard)
            {
                var review = await WorkingTreeIndexService.ReviewDiscardAsync(
                    repository.Path, command.Arguments.Files, CancellationToken.None).ConfigureAwait(false);
                return new CommandResponse<DiscardReviewResponse>
                {
                    CommandUniqueId = command.CommandUniqueId,
                    CommandType = command.CommandType,
                    IsSuccess = true,
                    Result = new DiscardReviewResponse { Review = review },
                };
            }

            if (command.CommandType != NativeMessageType.DiscardWorkingTreeChanges)
                return Failure(command, "Unexpected discard command.");
            await _workingTreeIndexService
                .DiscardChangesAsync(repository.Path, command.Arguments.Files, CancellationToken.None,
                    command.Arguments.ExpectedReview)
                .ConfigureAwait(false);
            return Success(command);
        }
        catch (Exception ex)
        {
            return Failure(command, ex.Message);
        }
    }

    private static CommandResponseBase Success(
        NativeCommand<DiscardWorkingTreeChangesCommandArguments> command) =>
        new CommandResponse<EmptyCommandArguments>
        {
            CommandUniqueId = command.CommandUniqueId,
            CommandType = command.CommandType,
            IsSuccess = true,
            Result = new EmptyCommandArguments(),
        };

    private static CommandResponseBase Failure(
        NativeCommand<DiscardWorkingTreeChangesCommandArguments> command,
        string errorMessage) =>
        new()
        {
            CommandUniqueId = command.CommandUniqueId,
            CommandType = command.CommandType,
            IsSuccess = false,
            ErrorMessage = errorMessage,
        };
}
