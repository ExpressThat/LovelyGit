using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using ExpressThat.LovelyGit.Services.Data.Repositorys;
using ExpressThat.LovelyGit.Services.Git.Checkout;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.Branches;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;

namespace ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.Checkout;

internal sealed class CheckoutTagCommandResolver(
    GitCheckoutCommandService checkout,
    KnownGitRepositorysRepository repositories)
    : BranchCommandResolverBase<CheckoutTagCommandArguments>(repositories, static args => args.RepositoryId)
{
    protected override JsonTypeInfo<CheckoutTagCommandArguments> ArgumentsJsonTypeInfo =>
        CheckoutJsonSerializerContext.Default.CheckoutTagCommandArguments;

    public override bool CanRespondTo(NativeCommand<JsonElement> command) =>
        command.CommandType == NativeMessageType.CheckoutTag;

    protected override Task RunAsync(ResolveSavedCheckout resolve, CheckoutTagCommandArguments args) =>
        checkout.CheckoutTagAsync(resolve, args.TagName, args.ExpectedCommitHash, CancellationToken.None);
}
