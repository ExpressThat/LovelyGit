using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using ExpressThat.LovelyGit.Services.Data.Repositorys;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.Tags;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;

namespace ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.Tags;

internal sealed class PushTagCommandResolver(
    GitTagCommandService tags,
    KnownGitRepositorysRepository repositories)
    : SavedCheckoutCommandResolver<PushTagCommandArguments>(repositories, static args => args.RepositoryId)
{
    protected override JsonTypeInfo<PushTagCommandArguments> ArgumentsJsonTypeInfo =>
        TagsJsonSerializerContext.Default.PushTagCommandArguments;

    public override bool CanRespondTo(NativeCommand<JsonElement> command) =>
        command.CommandType == NativeMessageType.PushTag;

    protected override Task RunAsync(ResolveSavedCheckout resolve, PushTagCommandArguments args) =>
        tags.PushTagAsync(resolve, args.RemoteName, args.TagName, CancellationToken.None);
}
