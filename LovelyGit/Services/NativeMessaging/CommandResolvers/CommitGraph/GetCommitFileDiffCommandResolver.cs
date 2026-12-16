using ExpressThat.LovelyGit.Services.Data.Repositorys;
using ExpressThat.LovelyGit.Services.Git.CommitGraph;
using ExpressThat.LovelyGit.Services.Git.CommitGraph.Models;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.CommitGraph;

internal class GetCommitFileDiffCommandResolver : CommandResponder<GetCommitFileDiffCommandArguments>
{
    private readonly KnownGitRepositorysRepository _knownGitRepositorysRepository;
    private readonly CommitFileDiffService _commitFileDiffService;

    protected override JsonTypeInfo<GetCommitFileDiffCommandArguments> ArgumentsJsonTypeInfo =>
        CommitGraphJsonSerializerContext.Default.GetCommitFileDiffCommandArguments;

    public GetCommitFileDiffCommandResolver(
        KnownGitRepositorysRepository knownGitRepositorysRepository,
        CommitFileDiffService commitFileDiffService)
    {
        _knownGitRepositorysRepository = knownGitRepositorysRepository;
        _commitFileDiffService = commitFileDiffService;
    }

    public override bool CanRespondTo(NativeCommand<JsonElement> command)
    {
        return command.CommandType == NativeMessageType.GetCommitFileDiff;
    }

    public override async Task<CommandResponseBase> Resolve(NativeCommand<GetCommitFileDiffCommandArguments> command)
    {
        if (command.Arguments == null || command.Arguments.RepositoryId == Guid.Empty)
        {
            return Failure(command, "RepositoryId is required.");
        }

        var args = command.Arguments;
        if (!GitObjectId.TryParse(args.CommitHash, out var commit))
            return Failure(command, "CommitHash is invalid.");
        if (string.IsNullOrWhiteSpace(args.Path) || args.Path.Contains('\0'))
            return Failure(command, "Path is required and must be a valid Git path.");
        if (args.OldPath?.Contains('\0') == true)
            return Failure(command, "OldPath is invalid.");
        if (!Enum.IsDefined(args.ViewMode))
            return Failure(command, "ViewMode is invalid.");
        if (args.ParentIndex < 0)
            return Failure(command, "ParentIndex cannot be negative.");

        string? comparison = null;
        if (!string.IsNullOrWhiteSpace(args.ComparisonCommitHash))
        {
            if (args.ParentIndex != 0)
                return Failure(command, "ParentIndex cannot be combined with ComparisonCommitHash.");
            if (!GitObjectId.TryParse(args.ComparisonCommitHash, commit.ObjectFormat, out var parsed))
                return Failure(command, "ComparisonCommitHash is invalid.");
            comparison = parsed.Value;
        }

        try
        {
            var checkout = await CommitDetailsSource.OpenSavedAsync(
                _knownGitRepositorysRepository.CreateReadResolver(args.RepositoryId), CancellationToken.None)
                .ConfigureAwait(false);
            var key = new CommitDiffKey(args.RepositoryId, commit.Value, args.Path, args.ViewMode,
                args.IgnoreWhitespace, args.OldPath);
            var response = await _commitFileDiffService
                .ReadDiffAsync(checkout, key, args.ParentIndex, comparison, CancellationToken.None)
                .ConfigureAwait(false);
            return Success(command, response);
        }
        catch (Exception ex)
        {
            return Failure(command, ex.Message);
        }
    }

    private static CommandResponse<CommitFileDiffResponse> Success(
        NativeCommand<GetCommitFileDiffCommandArguments> command,
        CommitFileDiffResponse response)
    {
        return new CommandResponse<CommitFileDiffResponse>
        {
            CommandUniqueId = command.CommandUniqueId,
            CommandType = command.CommandType,
            IsSuccess = true,
            Result = response,
        };
    }

    private static CommandResponseBase Failure(
        NativeCommand<GetCommitFileDiffCommandArguments> command,
        string errorMessage)
    {
        return new CommandResponseBase
        {
            CommandUniqueId = command.CommandUniqueId,
            CommandType = command.CommandType,
            IsSuccess = false,
            ErrorMessage = errorMessage,
        };
    }
}
