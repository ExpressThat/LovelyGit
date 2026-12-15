using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using ExpressThat.LovelyGit.Services.Data.Repositorys;
using ExpressThat.LovelyGit.Services.Git.Branches;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;

namespace ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.Branches;

internal sealed class ManageBranchUpstreamCommandResolver(
    KnownGitRepositorysRepository repositories,
    GitBranchCommandService branches)
    : SavedCheckoutCommandResolver<ManageBranchUpstreamCommandArguments>(repositories, static args => args.RepositoryId)
{
    protected override JsonTypeInfo<ManageBranchUpstreamCommandArguments> ArgumentsJsonTypeInfo =>
        BranchesJsonSerializerContext.Default.ManageBranchUpstreamCommandArguments;

    public override bool CanRespondTo(NativeCommand<JsonElement> command) =>
        command.CommandType == NativeMessageType.ManageBranchUpstream;

    protected override Task RunAsync(ResolveSavedCheckout resolve, ManageBranchUpstreamCommandArguments args)
    {
        if (string.IsNullOrWhiteSpace(args.BranchName))
        {
            throw new ArgumentException("Branch name is required.");
        }

        return string.IsNullOrWhiteSpace(args.UpstreamName)
            ? branches.UnsetBranchUpstreamAsync(resolve, args.BranchName, CancellationToken.None)
            : branches.SetBranchUpstreamAsync(resolve, args.BranchName, args.UpstreamName, CancellationToken.None);
    }
}
