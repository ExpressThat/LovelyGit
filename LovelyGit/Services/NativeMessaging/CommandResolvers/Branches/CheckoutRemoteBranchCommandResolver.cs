using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using ExpressThat.LovelyGit.Services.Data.Repositorys;
using ExpressThat.LovelyGit.Services.Git.Checkout;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;

namespace ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.Branches;

internal sealed class CheckoutRemoteBranchCommandResolver(
    GitCheckoutCommandService checkout,
    KnownGitRepositorysRepository repositories)
    : SavedCheckoutCommandResolver<CheckoutRemoteBranchCommandArguments>(repositories, static args => args.RepositoryId)
{
    protected override JsonTypeInfo<CheckoutRemoteBranchCommandArguments> ArgumentsJsonTypeInfo =>
        BranchesJsonSerializerContext.Default.CheckoutRemoteBranchCommandArguments;

    public override bool CanRespondTo(NativeCommand<JsonElement> command) =>
        command.CommandType == NativeMessageType.CheckoutRemoteBranch;

    protected override Task RunAsync(ResolveSavedCheckout resolve, CheckoutRemoteBranchCommandArguments args) =>
        checkout.CheckoutRemoteBranchAsync(
            resolve, args.RemoteBranchName, args.LocalBranchName, CancellationToken.None);
}
