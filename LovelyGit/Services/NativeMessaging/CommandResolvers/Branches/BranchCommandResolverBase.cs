using ExpressThat.LovelyGit.Services.Data.Repositorys;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;

namespace ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.Branches;

internal abstract class BranchCommandResolverBase<TArguments>(
    KnownGitRepositorysRepository repositories,
    Func<TArguments, Guid> repositoryId) : CommandResponder<TArguments>
{
    public sealed override async Task<CommandResponseBase> Resolve(NativeCommand<TArguments> command)
    {
        var args = command.Arguments;
        var id = args is null ? Guid.Empty : repositoryId(args);
        if (args is null || id == Guid.Empty)
        {
            return Respond(command, false, "RepositoryId is required.");
        }

        try
        {
            await repositories.WithVerifiedCheckoutAsync(id, resolve => RunAsync(resolve, args))
                .ConfigureAwait(false);
            return Respond(command, true);
        }
        catch (Exception exception)
        {
            return Respond(command, false, exception.Message);
        }
    }

    protected abstract Task RunAsync(ResolveSavedCheckout resolve, TArguments args);

    private static CommandResponseBase Respond(
        NativeCommand<TArguments> command,
        bool isSuccess,
        string? errorMessage = null) => new()
        {
            CommandUniqueId = command.CommandUniqueId,
            CommandType = command.CommandType,
            IsSuccess = isSuccess,
            ErrorMessage = errorMessage,
        };
}
