using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using ExpressThat.LovelyGit.Services.Data.Repositorys;
using ExpressThat.LovelyGit.Services.Git.Checkout;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.Branches;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;

namespace ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.WorkingTree;

internal sealed class CheckoutBranchCommandResolver(
    GitCheckoutCommandService checkout,
    KnownGitRepositorysRepository repositories)
    : BranchCommandResolverBase<CheckoutBranchCommandArguments>(repositories, static args => args.RepositoryId)
{
    protected override JsonTypeInfo<CheckoutBranchCommandArguments> ArgumentsJsonTypeInfo =>
        WorkingTreeJsonSerializerContext.Default.CheckoutBranchCommandArguments;

    public override bool CanRespondTo(NativeCommand<JsonElement> command) =>
        command.CommandType == NativeMessageType.CheckoutBranch;

    protected override Task RunAsync(ResolveSavedCheckout resolve, CheckoutBranchCommandArguments args) =>
        checkout.CheckoutBranchAsync(resolve, args.BranchName, CancellationToken.None);
}
