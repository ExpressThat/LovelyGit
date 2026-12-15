using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using ExpressThat.LovelyGit.Services.Data.Repositorys;
using ExpressThat.LovelyGit.Services.Git.Patches;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;

namespace ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.WorkingTree;

internal sealed class ChoosePatchFileCommandResolver : CommandResponder<ChoosePatchFileCommandArguments>
{
    private readonly PatchPreviewService _previewService;
    private readonly KnownGitRepositorysRepository _repositories;

    public ChoosePatchFileCommandResolver(
        PatchPreviewService previewService, KnownGitRepositorysRepository repositories)
    {
        _repositories = repositories;
        _previewService = previewService;
    }

    protected override JsonTypeInfo<ChoosePatchFileCommandArguments> ArgumentsJsonTypeInfo =>
        WorkingTreeJsonSerializerContext.Default.ChoosePatchFileCommandArguments;

    public override bool CanRespondTo(NativeCommand<JsonElement> command) =>
        command.CommandType == NativeMessageType.ChoosePatchFile;

    public override async Task<CommandResponseBase> Resolve(
        NativeCommand<ChoosePatchFileCommandArguments> command)
    {
        try
        {
            if (command.Arguments == null || command.Arguments.RepositoryId == Guid.Empty)
                throw new InvalidOperationException("RepositoryId is required.");

            var preview = await _repositories.ReadVerifiedCheckoutAsync(command.Arguments.RepositoryId,
                paths => _previewService.ChooseAndReadAsync(CancellationToken.None, paths)).ConfigureAwait(false);
            return new CommandResponse<PatchPreviewResponse>
            {
                CommandUniqueId = command.CommandUniqueId,
                CommandType = command.CommandType,
                IsSuccess = true,
                Result = preview,
            };
        }
        catch (Exception exception)
        {
            return new CommandResponseBase
            {
                CommandUniqueId = command.CommandUniqueId,
                CommandType = command.CommandType,
                IsSuccess = false,
                ErrorMessage = exception.Message,
            };
        }
    }
}
