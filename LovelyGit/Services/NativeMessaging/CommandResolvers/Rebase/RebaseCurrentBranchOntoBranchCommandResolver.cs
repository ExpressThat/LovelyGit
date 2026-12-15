using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using ExpressThat.LovelyGit.Services.Data.Repositorys;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.RepositoryOperations;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;

namespace ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.Rebase;

internal sealed class RebaseCurrentBranchOntoBranchCommandResolver(
    GitRepositoryOperationService operations,
    KnownGitRepositorysRepository repositories)
    : HistoryEditCommandResolver<RebaseCurrentBranchOntoBranchCommandArguments>(repositories, static args => args.RepositoryId)
{
    protected override JsonTypeInfo<RebaseCurrentBranchOntoBranchCommandArguments> ArgumentsJsonTypeInfo =>
        RebaseJsonSerializerContext.Default.RebaseCurrentBranchOntoBranchCommandArguments;

    public override bool CanRespondTo(NativeCommand<JsonElement> command) =>
        command.CommandType == NativeMessageType.RebaseCurrentBranchOntoBranch;

    protected override Task<GitRepositoryOperationOutcome> EditAsync(
        ResolveSavedCheckout resolve, RebaseCurrentBranchOntoBranchCommandArguments args) =>
        operations.RebaseAsync(resolve, args.BranchName, CancellationToken.None);
}
