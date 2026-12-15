using ExpressThat.LovelyGit.Services.Data.Repositorys;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;

namespace ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.RepositoryOperations;

internal abstract class HistoryCommandResolver<TArguments, TResult>(
    Func<TArguments, Guid> repositoryId) : CommandResponder<TArguments>
{
    public sealed override async Task<CommandResponseBase> Resolve(NativeCommand<TArguments> command)
    {
        try
        {
            var args = command.Arguments;
            var id = args == null ? Guid.Empty : repositoryId(args);
            if (args == null || id == Guid.Empty)
                throw new ArgumentException("RepositoryId is required.");

            var result = await RunAsync(id, args).ConfigureAwait(false);
            return new CommandResponse<TResult>
            {
                CommandType = command.CommandType,
                CommandUniqueId = command.CommandUniqueId,
                IsSuccess = true,
                Result = result,
            };
        }
        catch (Exception error)
        {
            return new CommandResponseBase
            {
                CommandType = command.CommandType,
                CommandUniqueId = command.CommandUniqueId,
                IsSuccess = false,
                ErrorMessage = error.Message,
            };
        }
    }

    protected abstract Task<TResult> RunAsync(Guid id, TArguments args);
}

internal abstract class HistoryEditCommandResolver<TArguments>(
    KnownGitRepositorysRepository repositories,
    Func<TArguments, Guid> repositoryId)
    : HistoryCommandResolver<TArguments, RepositoryOperationCommandResponse>(repositoryId)
{
    protected sealed override async Task<RepositoryOperationCommandResponse> RunAsync(Guid id, TArguments args)
    {
        var result = await repositories.WithVerifiedCheckoutAsync(
            id, resolve => EditAsync(resolve, args)).ConfigureAwait(false);
        return new RepositoryOperationCommandResponse
        {
            IsCompleted = result.IsCompleted,
            Operation = result.Operation,
            Message = result.Message,
        };
    }

    protected abstract Task<GitRepositoryOperationOutcome> EditAsync(ResolveSavedCheckout resolve, TArguments args);
}
