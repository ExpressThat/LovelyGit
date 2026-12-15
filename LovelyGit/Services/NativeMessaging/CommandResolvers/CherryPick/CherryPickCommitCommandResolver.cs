using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using ExpressThat.LovelyGit.Services.Data.Repositorys;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.RepositoryOperations;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;

namespace ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.CherryPick;

internal sealed class CherryPickCommitCommandResolver(
    GitRepositoryOperationService operations,
    KnownGitRepositorysRepository repositories)
    : HistoryEditCommandResolver<CherryPickCommitCommandArguments>(repositories, static args => args.RepositoryId)
{
    protected override JsonTypeInfo<CherryPickCommitCommandArguments> ArgumentsJsonTypeInfo =>
        CherryPickJsonSerializerContext.Default.CherryPickCommitCommandArguments;

    public override bool CanRespondTo(NativeCommand<JsonElement> command) =>
        command.CommandType == NativeMessageType.CherryPickCommit;

    protected override Task<GitRepositoryOperationOutcome> EditAsync(
        ResolveSavedCheckout resolve, CherryPickCommitCommandArguments args) =>
        operations.CherryPickAsync(resolve, args.CommitHashes, CancellationToken.None);
}
