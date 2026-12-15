using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using ExpressThat.LovelyGit.Services.Data.Repositorys;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.RepositoryOperations;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;

namespace ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.Merge;

internal sealed class MergeBranchIntoCurrentCommandResolver(
    GitRepositoryOperationService operations,
    KnownGitRepositorysRepository repositories)
    : HistoryEditCommandResolver<MergeBranchIntoCurrentCommandArguments>(repositories, static args => args.RepositoryId)
{
    protected override JsonTypeInfo<MergeBranchIntoCurrentCommandArguments> ArgumentsJsonTypeInfo =>
        MergeJsonSerializerContext.Default.MergeBranchIntoCurrentCommandArguments;

    public override bool CanRespondTo(NativeCommand<JsonElement> command) =>
        command.CommandType == NativeMessageType.MergeBranchIntoCurrent;

    protected override Task<GitRepositoryOperationOutcome> EditAsync(
        ResolveSavedCheckout resolve, MergeBranchIntoCurrentCommandArguments args) =>
        operations.MergeAsync(resolve, args.BranchName, CancellationToken.None);
}
