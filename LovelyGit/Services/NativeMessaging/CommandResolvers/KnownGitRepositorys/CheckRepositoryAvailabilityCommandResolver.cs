using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using ExpressThat.LovelyGit.Services.Data.Repositorys;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;
using ExpressThat.LovelyGit.Services.TypeGeneration;

namespace ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.KnownRepository;

[TypeSharp]
public record CheckRepositoryAvailabilityArguments
{
    public Guid KnownRepositoryId { get; set; }
}

internal sealed class CheckRepositoryAvailabilityCommandResolver(KnownGitRepositorysRepository repositories)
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
            return Failure("This repository is no longer in your saved list.");
        }

        var path = repository.Path;
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path) || !Directory.Exists(path))
        {
            return Failure("LovelyGit can’t reach the saved folder. It may have moved, or its drive may be disconnected.");
        }

        try
        {
            // Resolve only this root. Linked worktrees store HEAD and objects in different directories.
            var paths = await GitRepositoryDiscovery.ResolveRepositoryPathsAsync(path, CancellationToken.None)
                .ConfigureAwait(false);
            if (!File.Exists(Path.Combine(paths.WorktreeGitDirectory, "HEAD")) ||
                !Directory.Exists(Path.Combine(paths.GitDirectory, "objects")))
            {
                return Failure("Git metadata is missing or inaccessible. Check the worktree and its main repository.");
            }
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException
                                      or ArgumentException or NotSupportedException)
        {
            return Failure("LovelyGit can’t read the Git metadata in this folder. Check its .git entry and permissions.");
        }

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
