using ExpressThat.LovelyGit.Services.TypeGeneration;

namespace ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.Checkout;

[TypeSharp]
public sealed record CheckoutTagCommandArguments
{
    public Guid RepositoryId { get; init; }
    public string TagName { get; init; } = string.Empty;
    public string ExpectedCommitHash { get; init; } = string.Empty;
}

[TypeSharp]
public sealed record ReviewTagCheckoutCommandArguments
{
    public Guid RepositoryId { get; init; }
    public string TagName { get; init; } = string.Empty;
    public string SelectedObjectHash { get; init; } = string.Empty;
}

[TypeSharp]
public sealed record TagCheckoutReview
{
    public string CommitHash { get; init; } = string.Empty;
    public string Subject { get; init; } = string.Empty;
}
