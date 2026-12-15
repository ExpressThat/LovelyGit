using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using ExpressThat.LovelyGit.Services.Data.Repositorys;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.Tags;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;

namespace ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.Tags;

internal sealed class DeleteTagCommandResolver(
    GitTagCommandService tags,
    KnownGitRepositorysRepository repositories)
    : SavedCheckoutCommandResolver<DeleteTagCommandArguments>(repositories, static args => args.RepositoryId)
{
    protected override JsonTypeInfo<DeleteTagCommandArguments> ArgumentsJsonTypeInfo =>
        TagsJsonSerializerContext.Default.DeleteTagCommandArguments;

    public override bool CanRespondTo(NativeCommand<JsonElement> command) =>
        command.CommandType == NativeMessageType.DeleteTag;

    protected override Task RunAsync(ResolveSavedCheckout resolve, DeleteTagCommandArguments args) =>
        tags.DeleteTagAsync(resolve, args.TagName, CancellationToken.None);
}
