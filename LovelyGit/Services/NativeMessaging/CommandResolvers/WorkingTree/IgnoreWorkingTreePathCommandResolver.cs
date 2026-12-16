using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using ExpressThat.LovelyGit.Services.Data.Repositorys;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using ExpressThat.LovelyGit.Services.Git.WorkingTree.Models;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;

namespace ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.WorkingTree;

internal sealed class IgnoreWorkingTreePathCommandResolver
    : CommandResponder<IgnoreWorkingTreePathCommandArguments>
{
    private readonly KnownGitRepositorysRepository _knownRepositories;
    private readonly GitIgnoreService _service;
    private readonly WorkingTreeStatusListService _statusService;

    public IgnoreWorkingTreePathCommandResolver(
        KnownGitRepositorysRepository knownRepositories,
        GitIgnoreService service,
        WorkingTreeStatusListService statusService)
    {
        _knownRepositories = knownRepositories;
        _service = service;
        _statusService = statusService;
    }

    protected override JsonTypeInfo<IgnoreWorkingTreePathCommandArguments> ArgumentsJsonTypeInfo =>
        WorkingTreeJsonSerializerContext.Default.IgnoreWorkingTreePathCommandArguments;

    public override bool CanRespondTo(NativeCommand<JsonElement> command) =>
        command.CommandType == NativeMessageType.IgnoreWorkingTreePath;

    public override async Task<CommandResponseBase> Resolve(
        NativeCommand<IgnoreWorkingTreePathCommandArguments> command)
    {
        if (command.Arguments == null || command.Arguments.RepositoryId == Guid.Empty)
        {
            return Failure(command, "RepositoryId is required.");
        }

        try
        {
            var args = command.Arguments;
            var result = await _knownRepositories.WithVerifiedCheckoutAsync(args.RepositoryId, async resolve =>
            {
                var edit = await _service.AddExactPathAsync(resolve, args.Path, args.Target, CancellationToken.None)
                    .ConfigureAwait(false);
                if (args.Target == GitIgnoreTarget.Shared)
                {
                    edit.Result.TargetChanges = await TryReadSharedIgnoreStatusAsync(edit.Paths).ConfigureAwait(false);
                    await resolve.RecheckAfterGitAsync(edit.Paths).ConfigureAwait(false);
                }
                return edit.Result;
            }).ConfigureAwait(false);
            return new CommandResponse<GitIgnoreResult>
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

    private async Task<WorkingTreeChangesResponse?> TryReadSharedIgnoreStatusAsync(GitRepositoryPaths paths)
    {
        try
        {
            return await _statusService
                .GetChangesForPathAsync(paths, ".gitignore", CancellationToken.None)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            return null;
        }
    }

    private static CommandResponseBase Failure(
        NativeCommand<IgnoreWorkingTreePathCommandArguments> command,
        string message) =>
        new()
        {
            CommandUniqueId = command.CommandUniqueId,
            CommandType = command.CommandType,
            IsSuccess = false,
            ErrorMessage = message,
        };
}
