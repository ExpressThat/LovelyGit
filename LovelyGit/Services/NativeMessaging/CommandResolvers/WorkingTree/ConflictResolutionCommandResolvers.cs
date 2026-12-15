using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using ExpressThat.LovelyGit.Services.Data.Repositorys;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using ExpressThat.LovelyGit.Services.Git.WorkingTree.Models;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;

namespace ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.WorkingTree;

internal sealed class GetConflictResolutionCommandResolver(
    KnownGitRepositorysRepository repositories,
    ConflictResolutionService service) : CommandResponder<GetConflictResolutionCommandArguments>
{
    protected override JsonTypeInfo<GetConflictResolutionCommandArguments> ArgumentsJsonTypeInfo =>
        WorkingTreeJsonSerializerContext.Default.GetConflictResolutionCommandArguments;

    public override bool CanRespondTo(NativeCommand<JsonElement> command) =>
        command.CommandType == NativeMessageType.GetConflictResolution;

    public override async Task<CommandResponseBase> Resolve(
        NativeCommand<GetConflictResolutionCommandArguments> command)
    {
        try
        {
            var args = command.Arguments ?? throw new InvalidOperationException("Arguments are required.");
            if (args.RepositoryId == Guid.Empty) throw new InvalidOperationException("RepositoryId is required.");
            var result = await repositories.ReadVerifiedCheckoutAsync(args.RepositoryId, paths =>
                service.ReadAsync(paths.WorkTreeDirectory, args.Path, args.ViewMode, args.IgnoreWhitespace,
                    CancellationToken.None, paths)).ConfigureAwait(false);
            return new CommandResponse<ConflictResolutionResponse>
            {
                CommandUniqueId = command.CommandUniqueId,
                CommandType = command.CommandType,
                IsSuccess = true,
                Result = result,
            };
        }
        catch (Exception error)
        {
            return new CommandResponseBase
            {
                CommandUniqueId = command.CommandUniqueId,
                CommandType = command.CommandType,
                IsSuccess = false,
                ErrorMessage = error.Message,
            };
        }
    }
}

internal sealed class ResolveConflictCommandResolver(
    KnownGitRepositorysRepository repositories,
    ConflictResolutionService service)
    : SavedCheckoutCommandResolver<ResolveConflictCommandArguments>(repositories, static args => args.RepositoryId)
{
    protected override JsonTypeInfo<ResolveConflictCommandArguments> ArgumentsJsonTypeInfo =>
        WorkingTreeJsonSerializerContext.Default.ResolveConflictCommandArguments;

    public override bool CanRespondTo(NativeCommand<JsonElement> command) =>
        command.CommandType == NativeMessageType.ResolveConflict;

    protected override Task RunAsync(ResolveSavedCheckout resolve, ResolveConflictCommandArguments args) =>
        service.ResolveAsync(resolve, args.Path, args.ExpectedFingerprint,
            ConflictResultPayload.Expand(args.ResultText, args.ResultTextGzipBase64),
            args.Source, args.DeleteResult, CancellationToken.None);
}

internal sealed class OpenConflictInMergeToolCommandResolver(
    KnownGitRepositorysRepository repositories,
    ConflictExternalMergeToolService service)
    : SavedCheckoutCommandResolver<OpenConflictInMergeToolCommandArguments>(repositories, static args => args.RepositoryId)
{
    protected override JsonTypeInfo<OpenConflictInMergeToolCommandArguments> ArgumentsJsonTypeInfo =>
        WorkingTreeJsonSerializerContext.Default.OpenConflictInMergeToolCommandArguments;

    public override bool CanRespondTo(NativeCommand<JsonElement> command) =>
        command.CommandType == NativeMessageType.OpenConflictInMergeTool;

    protected override Task RunAsync(ResolveSavedCheckout resolve, OpenConflictInMergeToolCommandArguments args) =>
        service.OpenAsync(resolve, args.Path, CancellationToken.None);
}
