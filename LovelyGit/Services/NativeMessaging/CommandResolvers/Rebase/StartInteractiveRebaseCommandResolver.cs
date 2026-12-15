using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using ExpressThat.LovelyGit.Services.Data.Repositorys;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.Rebase;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.RepositoryOperations;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;

namespace ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.Rebase;

internal sealed class StartInteractiveRebaseCommandResolver(
    GitInteractiveRebaseService operations,
    KnownGitRepositorysRepository repositories)
    : HistoryEditCommandResolver<StartInteractiveRebaseCommandArguments>(repositories, static args => args.RepositoryId)
{
    protected override JsonTypeInfo<StartInteractiveRebaseCommandArguments> ArgumentsJsonTypeInfo =>
        RebaseJsonSerializerContext.Default.StartInteractiveRebaseCommandArguments;

    public override bool CanRespondTo(NativeCommand<JsonElement> command) =>
        command.CommandType == NativeMessageType.StartInteractiveRebase;

    protected override Task<GitRepositoryOperationOutcome> EditAsync(
        ResolveSavedCheckout resolve, StartInteractiveRebaseCommandArguments args) =>
        operations.StartAsync(resolve, args.BaseCommitHash, args.Plan, CancellationToken.None);
}
