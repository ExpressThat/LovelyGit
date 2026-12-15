using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using ExpressThat.LovelyGit.Services.Data.Repositorys;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.Stashes;
using ExpressThat.LovelyGit.Services.Git.CommitGraph.Models;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Refs;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;

namespace ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.WorkingTree;

internal sealed class StashCommandResolver : CommandResponder<StashCommandArguments>
{
    private readonly GitStashCommandService _stashCommands;
    private readonly KnownGitRepositorysRepository _knownRepositories;

    public StashCommandResolver(
        GitStashCommandService stashCommands,
        KnownGitRepositorysRepository knownRepositories)
    {
        _stashCommands = stashCommands;
        _knownRepositories = knownRepositories;
    }

    protected override JsonTypeInfo<StashCommandArguments> ArgumentsJsonTypeInfo =>
        WorkingTreeJsonSerializerContext.Default.StashCommandArguments;

    public override bool CanRespondTo(NativeCommand<JsonElement> command) =>
        command.CommandType == NativeMessageType.ManageStash;

    public override async Task<CommandResponseBase> Resolve(
        NativeCommand<StashCommandArguments> command)
    {
        var arguments = command.Arguments;
        if (arguments == null || arguments.RepositoryId == Guid.Empty)
        {
            return Failure(command, "RepositoryId is required.");
        }

        try
        {
            return await _knownRepositories.WithVerifiedCheckoutAsync(arguments.RepositoryId, async resolve =>
            {
                var paths = arguments.Action == StashAction.Branch
                    ? await _stashCommands.BranchFromStashAsync(
                        resolve,
                        arguments.Selector,
                        arguments.BranchName,
                        CancellationToken.None,
                        arguments.ExpectedCommitHash).ConfigureAwait(false)
                    : await _stashCommands.ExecuteAsync(
                        resolve,
                        arguments.Action,
                        arguments.Selector,
                        arguments.Message,
                        arguments.IncludeUntracked,
                        arguments.RestoreIndex,
                        arguments.SelectedOnly,
                        arguments.Paths,
                        CancellationToken.None,
                        arguments.ExpectedCommitHash).ConfigureAwait(false);

                return Result(command, await TryReadStashesAsync(resolve, paths).ConfigureAwait(false), false);
            }).ConfigureAwait(false);
        }
        catch (StashSelectionChangedException)
        {
            return Result(command, null, true);
        }
        catch (StashCleanupException error)
        {
            return Result(command, null, false, error.Message);
        }
        catch (Exception ex)
        {
            return Failure(command, ex.Message);
        }
    }

    private static CommandResponseBase Result(
        NativeCommand<StashCommandArguments> command,
        List<RepositoryStashItem>? stashes,
        bool selectionChanged,
        string? appliedWarning = null) =>
        new CommandResponse<StashCommandResponse>
        {
            CommandUniqueId = command.CommandUniqueId,
            CommandType = command.CommandType,
            IsSuccess = true,
            Result = new StashCommandResponse
            {
                Stashes = stashes,
                SelectionChanged = selectionChanged,
                AppliedWarning = appliedWarning,
            },
        };

    internal static async Task<List<RepositoryStashItem>?> TryReadStashesAsync(
        ResolveSavedCheckout resolve, GitRepositoryPaths? verified = null)
    {
        try
        {
            var paths = verified ?? await resolve(default).ConfigureAwait(false);
            var objectFormat = await GitRepositoryDiscovery.ReadObjectFormatAsync(
                paths.GitDirectory, CancellationToken.None).ConfigureAwait(false);
            var stashes = await GitStashReader.ReadAsync(
                paths.GitDirectory, objectFormat, CancellationToken.None).ConfigureAwait(false);
            await resolve.RecheckAsync(paths, default).ConfigureAwait(false);
            return stashes.Select(stash => new RepositoryStashItem
            {
                Selector = stash.Selector,
                CommitHash = stash.Target.ToString(),
                Message = stash.Message,
                CreatedAtUnixSeconds = stash.CreatedAtUnixSeconds,
            }).ToList();
        }
        catch
        {
            return null;
        }
    }

    private static CommandResponseBase Failure(
        NativeCommand<StashCommandArguments> command,
        string errorMessage) =>
        new()
        {
            CommandUniqueId = command.CommandUniqueId,
            CommandType = command.CommandType,
            IsSuccess = false,
            ErrorMessage = errorMessage,
        };
}
