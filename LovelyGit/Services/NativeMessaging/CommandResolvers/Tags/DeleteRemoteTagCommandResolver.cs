using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using ExpressThat.LovelyGit.Services.Data.Repositorys;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.Tags;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;

namespace ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.Tags;

internal sealed class DeleteRemoteTagCommandResolver(
    GitTagCommandService tags,
    KnownGitRepositorysRepository repositories)
    : SavedCheckoutCommandResolver<DeleteRemoteTagCommandArguments>(repositories, static args => args.RepositoryId)
{
    protected override JsonTypeInfo<DeleteRemoteTagCommandArguments> ArgumentsJsonTypeInfo =>
        TagsJsonSerializerContext.Default.DeleteRemoteTagCommandArguments;

    public override bool CanRespondTo(NativeCommand<JsonElement> command) =>
        command.CommandType == NativeMessageType.DeleteRemoteTag;

    protected override Task RunAsync(ResolveSavedCheckout resolve, DeleteRemoteTagCommandArguments args) =>
        tags.DeleteRemoteTagAsync(resolve, args.RemoteName, args.TagName, CancellationToken.None);
}
