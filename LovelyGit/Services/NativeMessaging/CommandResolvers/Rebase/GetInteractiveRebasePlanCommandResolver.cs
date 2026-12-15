using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using ExpressThat.LovelyGit.Services.Data.Repositorys;
using ExpressThat.LovelyGit.Services.Git.Rebase;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.RepositoryOperations;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;

namespace ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.Rebase;

internal sealed class GetInteractiveRebasePlanCommandResolver(KnownGitRepositorysRepository repositories)
    : HistoryCommandResolver<GetInteractiveRebasePlanCommandArguments, InteractiveRebasePlanResponse>(
        static args => args.RepositoryId)
{
    protected override JsonTypeInfo<GetInteractiveRebasePlanCommandArguments> ArgumentsJsonTypeInfo =>
        RebaseJsonSerializerContext.Default.GetInteractiveRebasePlanCommandArguments;

    public override bool CanRespondTo(NativeCommand<JsonElement> command) =>
        command.CommandType == NativeMessageType.GetInteractiveRebasePlan;

    protected override Task<InteractiveRebasePlanResponse> RunAsync(Guid id, GetInteractiveRebasePlanCommandArguments args) =>
        repositories.ReadVerifiedCheckoutAsync(id, paths =>
            NativeInteractiveRebasePlanReader.ReadAsync(paths, args.BaseCommitHash, CancellationToken.None));
}
