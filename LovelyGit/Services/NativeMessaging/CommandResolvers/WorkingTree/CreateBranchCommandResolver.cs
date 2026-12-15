using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using ExpressThat.LovelyGit.Services.Data.Repositorys;
using ExpressThat.LovelyGit.Services.Git.Branches;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.Branches;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;

namespace ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.WorkingTree;

internal sealed class CreateBranchCommandResolver(
    GitBranchCommandService branches,
    KnownGitRepositorysRepository repositories)
    : BranchCommandResolverBase<CreateBranchCommandArguments>(repositories, static args => args.RepositoryId)
{
    protected override JsonTypeInfo<CreateBranchCommandArguments> ArgumentsJsonTypeInfo =>
        WorkingTreeJsonSerializerContext.Default.CreateBranchCommandArguments;

    public override bool CanRespondTo(NativeCommand<JsonElement> command) =>
        command.CommandType == NativeMessageType.CreateBranch;

    protected override Task RunAsync(ResolveSavedCheckout resolve, CreateBranchCommandArguments args) =>
        args.Checkout
            ? branches.CreateAsync(resolve, args.BranchName, args.StartPoint, CancellationToken.None)
            : branches.CreateBranchAsync(resolve, args.BranchName, args.StartPoint ?? "HEAD", CancellationToken.None);
}
