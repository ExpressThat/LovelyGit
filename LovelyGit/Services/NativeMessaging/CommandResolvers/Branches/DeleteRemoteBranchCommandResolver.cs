using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using ExpressThat.LovelyGit.Services.Data.Repositorys;
using ExpressThat.LovelyGit.Services.Git.Branches;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;

namespace ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.Branches;

internal sealed class DeleteRemoteBranchCommandResolver(
    GitBranchCommandService branches,
    KnownGitRepositorysRepository repositories)
    : SavedCheckoutCommandResolver<DeleteRemoteBranchCommandArguments>(repositories, static args => args.RepositoryId)
{
    protected override JsonTypeInfo<DeleteRemoteBranchCommandArguments> ArgumentsJsonTypeInfo =>
        BranchesJsonSerializerContext.Default.DeleteRemoteBranchCommandArguments;

    public override bool CanRespondTo(NativeCommand<JsonElement> command) =>
        command.CommandType == NativeMessageType.DeleteRemoteBranch;

    protected override Task RunAsync(ResolveSavedCheckout resolve, DeleteRemoteBranchCommandArguments args) =>
        branches.DeleteRemoteBranchAsync(resolve, args.RemoteBranchName, CancellationToken.None);
}
