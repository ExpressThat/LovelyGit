using System.Text.Json.Serialization;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.WorkingTree;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;

namespace ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.Checkout;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(CheckoutBranchCommandArguments))]
[JsonSerializable(typeof(CheckoutTagCommandArguments))]
[JsonSerializable(typeof(ReviewTagCheckoutCommandArguments))]
[JsonSerializable(typeof(TagCheckoutReview))]
[JsonSerializable(typeof(CommandResponse<TagCheckoutReview>))]
internal partial class CheckoutJsonSerializerContext : JsonSerializerContext;
