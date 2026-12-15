using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using ExpressThat.LovelyGit.Services.Data.Repositorys;
using ExpressThat.LovelyGit.Services.Git.Branches;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;

namespace ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.Branches;

internal sealed class PushBranchCommandResolver(
    GitBranchCommandService branches,
    KnownGitRepositorysRepository repositories)
    : SavedCheckoutCommandResolver<PushBranchCommandArguments>(repositories, static args => args.RepositoryId)
{
    protected override JsonTypeInfo<PushBranchCommandArguments> ArgumentsJsonTypeInfo =>
        BranchesJsonSerializerContext.Default.PushBranchCommandArguments;

    public override bool CanRespondTo(NativeCommand<JsonElement> command) =>
        command.CommandType == NativeMessageType.PushBranch;

    protected override Task RunAsync(ResolveSavedCheckout resolve, PushBranchCommandArguments args) =>
        branches.PushBranchAsync(resolve, args.RemoteName, args.BranchName, CancellationToken.None);
}
