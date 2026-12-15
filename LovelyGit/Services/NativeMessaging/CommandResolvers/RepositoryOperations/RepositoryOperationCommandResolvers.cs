using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using ExpressThat.LovelyGit.Services.Data.Repositorys;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Operations;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;

namespace ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.RepositoryOperations;

internal sealed class GetRepositoryOperationStateCommandResolver(KnownGitRepositorysRepository repositories)
    : HistoryCommandResolver<GetRepositoryOperationStateCommandArguments, RepositoryOperationStateResponse>(
        static args => args.RepositoryId)
{
    protected override JsonTypeInfo<GetRepositoryOperationStateCommandArguments> ArgumentsJsonTypeInfo =>
        RepositoryOperationsJsonSerializerContext.Default.GetRepositoryOperationStateCommandArguments;

    public override bool CanRespondTo(NativeCommand<JsonElement> command) =>
        command.CommandType == NativeMessageType.GetRepositoryOperationState;

    protected override async Task<RepositoryOperationStateResponse> RunAsync(
        Guid id, GetRepositoryOperationStateCommandArguments args)
    {
        var review = await repositories.ReadVerifiedCheckoutAsync(
            id, paths => GitOperationReview.ReadAsync(paths, CancellationToken.None)).ConfigureAwait(false);
        return new RepositoryOperationStateResponse { Operation = review?.Kind, OperationId = review?.Id };
    }
}

internal sealed class ContinueRepositoryOperationCommandResolver(
    GitRepositoryOperationService operations,
    KnownGitRepositorysRepository repositories)
    : HistoryEditCommandResolver<RepositoryOperationCommandArguments>(repositories, static args => args.RepositoryId)
{
    protected override JsonTypeInfo<RepositoryOperationCommandArguments> ArgumentsJsonTypeInfo =>
        RepositoryOperationsJsonSerializerContext.Default.RepositoryOperationCommandArguments;

    public override bool CanRespondTo(NativeCommand<JsonElement> command) =>
        command.CommandType == NativeMessageType.ContinueRepositoryOperation;

    protected override Task<GitRepositoryOperationOutcome> EditAsync(
        ResolveSavedCheckout resolve, RepositoryOperationCommandArguments args) =>
        operations.ContinueAsync(resolve, args.Operation, args.ExpectedOperationId, CancellationToken.None);
}

internal sealed class AbortRepositoryOperationCommandResolver(
    GitRepositoryOperationService operations,
    KnownGitRepositorysRepository repositories)
    : HistoryCommandResolver<RepositoryOperationCommandArguments, EmptyCommandArguments>(static args => args.RepositoryId)
{
    protected override JsonTypeInfo<RepositoryOperationCommandArguments> ArgumentsJsonTypeInfo =>
        RepositoryOperationsJsonSerializerContext.Default.RepositoryOperationCommandArguments;

    public override bool CanRespondTo(NativeCommand<JsonElement> command) =>
        command.CommandType == NativeMessageType.AbortRepositoryOperation;

    protected override async Task<EmptyCommandArguments> RunAsync(Guid id, RepositoryOperationCommandArguments args)
    {
        await repositories.WithVerifiedCheckoutAsync(id, resolve =>
            operations.AbortAsync(resolve, args.Operation, args.ExpectedOperationId, CancellationToken.None))
            .ConfigureAwait(false);
        return new EmptyCommandArguments();
    }
}
