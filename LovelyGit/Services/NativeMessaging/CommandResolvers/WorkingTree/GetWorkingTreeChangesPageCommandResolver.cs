using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using ExpressThat.LovelyGit.Services.Data.Models;
using ExpressThat.LovelyGit.Services.Data.Repositorys;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using ExpressThat.LovelyGit.Services.Git.WorkingTree.Models;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;

namespace ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.WorkingTree;

internal sealed class GetWorkingTreeChangesPageCommandResolver
    : CommandResponder<GetWorkingTreeChangesPageCommandArguments>
{
    private readonly KnownGitRepositorysRepository _repositories;
    private readonly WorkingTreePagedStatusService _status;

    public GetWorkingTreeChangesPageCommandResolver(
        KnownGitRepositorysRepository repositories,
        WorkingTreePagedStatusService status)
    {
        _repositories = repositories;
        _status = status;
    }

    protected override JsonTypeInfo<GetWorkingTreeChangesPageCommandArguments> ArgumentsJsonTypeInfo =>
        WorkingTreeJsonSerializerContext.Default.GetWorkingTreeChangesPageCommandArguments;

    public override bool CanRespondTo(NativeCommand<JsonElement> command) =>
        command.CommandType == NativeMessageType.GetWorkingTreeChangesPage;

    public override async Task<CommandResponseBase> Resolve(
        NativeCommand<GetWorkingTreeChangesPageCommandArguments> command)
    {
        if (command.Arguments is not { RepositoryId: var repositoryId } || repositoryId == Guid.Empty)
            return Failure(command, "RepositoryId is required.");
        KnownGitRepository? repository = await _repositories.FindByIdAsync(repositoryId);
        if (repository is null || string.IsNullOrWhiteSpace(repository.Path))
            return Failure(command, "Known repository not found.");
        if (!Enum.TryParse<WorkingTreePageGroup>(command.Arguments.Group, out var group))
            return Failure(command, "Group must be Working or Staged.");
        try
        {
            var result = await _status.GetPageAsync(
                    repository.Path,
                    command.Arguments.SnapshotId,
                    group,
                    command.Arguments.Offset,
                    command.Arguments.Limit,
                    CancellationToken.None)
                .ConfigureAwait(false);
            return new CommandResponse<WorkingTreeChangesPageResponse>
            {
                CommandUniqueId = command.CommandUniqueId,
                CommandType = command.CommandType,
                IsSuccess = true,
                Result = result,
            };
        }
        catch (Exception exception)
        {
            return Failure(command, exception.Message);
        }
    }

    private static CommandResponseBase Failure(
        NativeCommand<GetWorkingTreeChangesPageCommandArguments> command,
        string message) => new()
    {
        CommandUniqueId = command.CommandUniqueId,
        CommandType = command.CommandType,
        ErrorMessage = message,
        IsSuccess = false,
    };
}
