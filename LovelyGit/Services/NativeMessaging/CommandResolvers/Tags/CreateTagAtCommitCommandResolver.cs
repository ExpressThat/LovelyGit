using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using ExpressThat.LovelyGit.Services.Data.Repositorys;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.Tags;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;

namespace ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.Tags;

internal sealed class CreateTagAtCommitCommandResolver(
    GitTagCommandService tags,
    KnownGitRepositorysRepository repositories)
    : SavedCheckoutCommandResolver<CreateTagAtCommitCommandArguments>(repositories, static args => args.RepositoryId)
{
    protected override JsonTypeInfo<CreateTagAtCommitCommandArguments> ArgumentsJsonTypeInfo =>
        TagsJsonSerializerContext.Default.CreateTagAtCommitCommandArguments;

    public override bool CanRespondTo(NativeCommand<JsonElement> command) =>
        command.CommandType == NativeMessageType.CreateTagAtCommit;

    protected override Task RunAsync(ResolveSavedCheckout resolve, CreateTagAtCommitCommandArguments args) =>
        tags.CreateTagAsync(
            resolve, args.TagName, args.CommitHash, args.IsAnnotated, args.Sign, args.Message, CancellationToken.None);
}
