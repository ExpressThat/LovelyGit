using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using ExpressThat.LovelyGit.Services.Data.Repositorys;
using ExpressThat.LovelyGit.Services.Git.Branches;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;

namespace ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.Branches;

internal sealed class RenameBranchCommandResolver(
    GitBranchCommandService branches,
    KnownGitRepositorysRepository repositories)
    : SavedCheckoutCommandResolver<RenameBranchCommandArguments>(repositories, static args => args.RepositoryId)
{
    protected override JsonTypeInfo<RenameBranchCommandArguments> ArgumentsJsonTypeInfo =>
        BranchesJsonSerializerContext.Default.RenameBranchCommandArguments;

    public override bool CanRespondTo(NativeCommand<JsonElement> command) =>
        command.CommandType == NativeMessageType.RenameBranch;

    protected override Task RunAsync(ResolveSavedCheckout resolve, RenameBranchCommandArguments args) =>
        branches.RenameBranchAsync(resolve, args.BranchName, args.NewBranchName, CancellationToken.None);
}
