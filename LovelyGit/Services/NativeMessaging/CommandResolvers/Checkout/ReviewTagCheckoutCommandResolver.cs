using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using ExpressThat.LovelyGit.Services.Data.Repositorys;
using ExpressThat.LovelyGit.Services.Git.Checkout;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;

namespace ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.Checkout;

internal sealed class ReviewTagCheckoutCommandResolver(KnownGitRepositorysRepository repositories)
    : CommandResponder<ReviewTagCheckoutCommandArguments>
{
    protected override JsonTypeInfo<ReviewTagCheckoutCommandArguments> ArgumentsJsonTypeInfo =>
        CheckoutJsonSerializerContext.Default.ReviewTagCheckoutCommandArguments;

    public override bool CanRespondTo(NativeCommand<JsonElement> command) =>
        command.CommandType == NativeMessageType.ReviewTagCheckout;

    public override async Task<CommandResponseBase> Resolve(NativeCommand<ReviewTagCheckoutCommandArguments> command)
    {
        try
        {
            var args = command.Arguments;
            if (args == null || args.RepositoryId == Guid.Empty)
                throw new ArgumentException("RepositoryId is required.");
            var review = await repositories.WithVerifiedCheckoutAsync(args.RepositoryId, resolve =>
                GitCheckoutCommandService.ReviewTagAsync(
                    resolve, args.TagName, args.SelectedObjectHash, CancellationToken.None)).ConfigureAwait(false);
            return new CommandResponse<TagCheckoutReview>
            {
                CommandUniqueId = command.CommandUniqueId,
                CommandType = command.CommandType,
                IsSuccess = true,
                Result = review,
            };
        }
        catch (Exception error)
        {
            return new CommandResponseBase
            {
                CommandUniqueId = command.CommandUniqueId,
                CommandType = command.CommandType,
                IsSuccess = false,
                ErrorMessage = error.Message,
            };
        }
    }
}
