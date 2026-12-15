using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using ExpressThat.LovelyGit.Services.Data.Repositorys;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using ExpressThat.LovelyGit.Services.Git.WorkingTree.Models;

namespace ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.WorkingTree;

internal sealed class WorkingTreeHunkCommandResolver
    : CommandResponder<StageWorkingTreeHunkCommandArguments>
{
    private readonly KnownGitRepositorysRepository _repositories;
    private readonly WorkingTreeIndexService _index;

    protected override JsonTypeInfo<StageWorkingTreeHunkCommandArguments> ArgumentsJsonTypeInfo =>
        WorkingTreeJsonSerializerContext.Default.StageWorkingTreeHunkCommandArguments;

    public WorkingTreeHunkCommandResolver(
        KnownGitRepositorysRepository repositories,
        WorkingTreeIndexService index)
    {
        _repositories = repositories;
        _index = index;
    }

    public override bool CanRespondTo(NativeCommand<JsonElement> command) =>
        command.CommandType is NativeMessageType.StageWorkingTreeHunk or
            NativeMessageType.UnstageWorkingTreeHunk;

    public override async Task<CommandResponseBase> Resolve(
        NativeCommand<StageWorkingTreeHunkCommandArguments> command)
    {
        var arguments = command.Arguments;
        if (arguments == null || arguments.RepositoryId == Guid.Empty)
        {
            return Failure(command, "RepositoryId is required.");
        }

        try
        {
            var reverse = command.CommandType == NativeMessageType.UnstageWorkingTreeHunk;
            await _repositories.WithVerifiedCheckoutAsync(arguments.RepositoryId, resolve =>
                _index.ApplyHunkAsync(
                    resolve, arguments.Path, arguments.Group, arguments.Lines, reverse, CancellationToken.None))
                .ConfigureAwait(false);
            return Success(command);
        }
        catch (Exception exception)
        {
            return Failure(command, exception.Message);
        }
    }

    internal static WorkingTreePatchLine ToLine(StageWorkingTreeLineCommandArguments args) => new()
    {
        ChangeType = args.ChangeType,
        OldLineNumber = args.OldLineNumber,
        NewLineNumber = args.NewLineNumber,
        OldText = args.OldText ?? string.Empty,
        NewText = args.NewText ?? string.Empty,
        OldLineEnding = args.OldLineEnding,
        NewLineEnding = args.NewLineEnding,
    };

    private static CommandResponseBase Success(
        NativeCommand<StageWorkingTreeHunkCommandArguments> command) =>
        new CommandResponse<EmptyCommandArguments>
        {
            CommandUniqueId = command.CommandUniqueId,
            CommandType = command.CommandType,
            IsSuccess = true,
            Result = new EmptyCommandArguments(),
        };

    private static CommandResponseBase Failure(
        NativeCommand<StageWorkingTreeHunkCommandArguments> command,
        string message) =>
        new()
        {
            CommandUniqueId = command.CommandUniqueId,
            CommandType = command.CommandType,
            IsSuccess = false,
            ErrorMessage = message,
        };
}
