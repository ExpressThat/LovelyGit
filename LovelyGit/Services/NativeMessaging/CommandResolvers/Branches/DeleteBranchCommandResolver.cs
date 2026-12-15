using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using ExpressThat.LovelyGit.Services.Data.Repositorys;
using ExpressThat.LovelyGit.Services.Git.Branches;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;

namespace ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.Branches;

internal sealed class DeleteBranchCommandResolver(
    GitBranchCommandService branches,
    KnownGitRepositorysRepository repositories)
    : SavedCheckoutCommandResolver<DeleteBranchCommandArguments>(repositories, static args => args.RepositoryId)
{
    protected override JsonTypeInfo<DeleteBranchCommandArguments> ArgumentsJsonTypeInfo =>
        BranchesJsonSerializerContext.Default.DeleteBranchCommandArguments;

    public override bool CanRespondTo(NativeCommand<JsonElement> command) =>
        command.CommandType == NativeMessageType.DeleteBranch;

    protected override Task RunAsync(ResolveSavedCheckout resolve, DeleteBranchCommandArguments args) =>
        branches.DeleteBranchAsync(resolve, args.BranchName, args.Force, CancellationToken.None);
}
