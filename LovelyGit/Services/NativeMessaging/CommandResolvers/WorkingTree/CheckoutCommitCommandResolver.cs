using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using ExpressThat.LovelyGit.Services.Data.Repositorys;
using ExpressThat.LovelyGit.Services.Git.Checkout;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.Branches;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;

namespace ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.WorkingTree;

internal sealed class CheckoutCommitCommandResolver(
    GitCheckoutCommandService checkout,
    KnownGitRepositorysRepository repositories)
    : BranchCommandResolverBase<CheckoutCommitCommandArguments>(repositories, static args => args.RepositoryId)
{
    protected override JsonTypeInfo<CheckoutCommitCommandArguments> ArgumentsJsonTypeInfo =>
        WorkingTreeJsonSerializerContext.Default.CheckoutCommitCommandArguments;

    public override bool CanRespondTo(NativeCommand<JsonElement> command) =>
        command.CommandType == NativeMessageType.CheckoutCommit;

    protected override Task RunAsync(ResolveSavedCheckout resolve, CheckoutCommitCommandArguments args) =>
        checkout.CheckoutCommitDetachedAsync(resolve, args.CommitHash, CancellationToken.None);
}
