using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using ExpressThat.LovelyGit.Services.Data.Repositorys;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.RepositoryOperations;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;

namespace ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.Revert;

internal sealed class RevertCommitCommandResolver(
    GitRepositoryOperationService operations,
    KnownGitRepositorysRepository repositories)
    : HistoryEditCommandResolver<RevertCommitCommandArguments>(repositories, static args => args.RepositoryId)
{
    protected override JsonTypeInfo<RevertCommitCommandArguments> ArgumentsJsonTypeInfo =>
        RevertJsonSerializerContext.Default.RevertCommitCommandArguments;

    public override bool CanRespondTo(NativeCommand<JsonElement> command) =>
        command.CommandType == NativeMessageType.RevertCommit;

    protected override Task<GitRepositoryOperationOutcome> EditAsync(
        ResolveSavedCheckout resolve, RevertCommitCommandArguments args) =>
        operations.RevertAsync(resolve, args.CommitHashes, CancellationToken.None);
}
