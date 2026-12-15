using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using ExpressThat.LovelyGit.Services.Data.Models;
using ExpressThat.LovelyGit.Services.Data.Repositorys;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;
using ExpressThat.LovelyGit.Services.Settings;
using ExpressThat.LovelyGit.Services.TypeGeneration;

namespace ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.KnownRepository;

[TypeSharp]
public record ReconnectRepositoryArguments
{
    public Guid KnownRepositoryId { get; set; }
    public string ExpectedPath { get; set; } = "";
    public string NewPath { get; set; } = "";
}

internal sealed class ReconnectRepositoryCommandResolver(
    KnownGitRepositorysRepository repositories,
    SettingsManager settings,
    WorkingTreeWatcherService watcher) : CommandResponder<ReconnectRepositoryArguments>
{
    protected override JsonTypeInfo<ReconnectRepositoryArguments> ArgumentsJsonTypeInfo =>
        KnownRepositoriesJsonSerializerContext.Default.ReconnectRepositoryArguments;

    public override bool CanRespondTo(NativeCommand<JsonElement> command) =>
        command.CommandType == NativeMessageType.ReconnectRepository;

    public override async Task<CommandResponseBase> Resolve(NativeCommand<ReconnectRepositoryArguments> command)
    {
        if (command.Arguments is not { } args || args.KnownRepositoryId == Guid.Empty ||
            string.IsNullOrWhiteSpace(args.ExpectedPath) || !Path.IsPathFullyQualified(args.ExpectedPath))
        {
            return Failure("A saved repository and its previous path are required.");
        }

        if (string.IsNullOrWhiteSpace(args.NewPath) || !Path.IsPathFullyQualified(args.NewPath.Trim()))
        {
            return Failure("Enter the full path of the moved repository.");
        }

        KnownGitRepository updated;
        try
        {
            var current = await repositories.TryFindByIdAsync(args.KnownRepositoryId).ConfigureAwait(false);
            if (current == null) return Failure(KnownGitRepositorysRepository.MissingRepositoryMessage);
            if (!string.Equals(current.Path, args.ExpectedPath, StringComparison.Ordinal))
            {
                return Failure("The saved path changed. Reopen the tab before reconnecting.");
            }

            var path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(args.NewPath.Trim()));
            if (!Directory.Exists(path)) return Failure("The selected folder is missing or inaccessible.");
            var error = await RepositoryRootCheck.GetErrorAsync(path, validateHead: true).ConfigureAwait(false);
            if (error != null) return Failure(error);
            if (await RepositoryRootCheck.GetErrorAsync(current.Path).ConfigureAwait(false) == null)
            {
                return Failure("The saved folder is available again. Use Try again to reopen it.");
            }

            updated = await repositories.ReconnectAsync(current.Id, args.ExpectedPath, path).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            return Failure(exception.Message);
        }

        // The current ID does not change, so the settings observer will not fire.
        try
        {
            if (await settings.GetSetting(SettingsResolver.CurrentGitRepositoryId).ConfigureAwait(false) == updated.Id)
            {
                await watcher.SwitchActiveRepositoryAsync(updated.Id).ConfigureAwait(false);
            }
        }
        catch (Exception exception)
        {
            // The move was committed. A watcher error must not prompt another database update.
            Trace.TraceWarning("Could not refresh the working tree watcher after reconnecting: {0}", exception);
        }

        return new CommandResponse<KnownGitRepository>
        {
            CommandType = command.CommandType,
            CommandUniqueId = command.CommandUniqueId,
            IsSuccess = true,
            Result = updated,
        };

        CommandResponseBase Failure(string message) => new()
        {
            CommandType = command.CommandType,
            CommandUniqueId = command.CommandUniqueId,
            IsSuccess = false,
            ErrorMessage = message,
        };
    }
}
