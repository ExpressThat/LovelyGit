using System.Threading.Channels;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

namespace ExpressThat.LovelyGit.Services.Git.WorkingTree;

internal sealed class GitMaintenanceScheduler : BackgroundService, IGitMaintenanceScheduler
{
    private static readonly TimeSpan DefaultSettleDelay = TimeSpan.FromMilliseconds(500);
    private readonly TimeSpan _settleDelay;
    private readonly Func<string, CancellationToken, Task> _runMaintenance;
    private readonly ILogger<GitMaintenanceScheduler>? _logger;
    private const int Capacity = 32;
    private readonly Channel<Request> _requests = Channel.CreateBounded<Request>(
        new BoundedChannelOptions(Capacity)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
            SingleWriter = false,
        });

    public GitMaintenanceScheduler(
        GitCliService gitCliService,
        ILogger<GitMaintenanceScheduler>? logger = null)
        : this(
            async (repositoryPath, cancellationToken) =>
            {
                await gitCliService.ExecuteBufferedAsync(
                    ["maintenance", "run", "--auto", "--quiet"],
                    repositoryPath,
                    validateExitCode: false,
                    cancellationToken).ConfigureAwait(false);
            },
            DefaultSettleDelay,
            logger)
    {
    }

    internal GitMaintenanceScheduler(
        Func<string, CancellationToken, Task> runMaintenance,
        TimeSpan settleDelay,
        ILogger<GitMaintenanceScheduler>? logger = null)
    {
        _runMaintenance = runMaintenance;
        _settleDelay = settleDelay;
        _logger = logger;
    }

    public void Schedule(GitRepositoryPaths paths, ResolveSavedCheckout resolve) =>
        _requests.Writer.TryWrite(new Request(paths, resolve));

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var batch = new Dictionary<string, Request>(StringComparer.Ordinal);
        try
        {
            while (await _requests.Reader.WaitToReadAsync(stoppingToken).ConfigureAwait(false))
            {
                if (_settleDelay > TimeSpan.Zero)
                    await Task.Delay(_settleDelay, stoppingToken).ConfigureAwait(false);

                // One automatic check covers a burst of commits in the same
                // checkout. Bound the drain so a busy producer can't starve it.
                for (var i = 0; i < Capacity && _requests.Reader.TryRead(out var request); i++)
                    batch[request.Paths.WorkTreeDirectory] = request;

                foreach (var item in batch.Values)
                {
                    stoppingToken.ThrowIfCancellationRequested();
                    await RunVerifiedAsync(item, stoppingToken).ConfigureAwait(false);
                }
                batch.Clear();
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    private async Task RunVerifiedAsync(Request request, CancellationToken token)
    {
        try
        {
            // A removed tab, moved worktree or replacement checkout invalidates
            // the original resolver even when the folder name still matches.
            await request.Resolve.RecheckAsync(request.Paths, token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            await _runMaintenance(request.Paths.WorkTreeDirectory, token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger?.LogDebug(exception, "Deferred Git maintenance did not complete for {RepositoryPath}.",
                request.Paths.WorkTreeDirectory);
        }
    }

    private sealed record Request(GitRepositoryPaths Paths, ResolveSavedCheckout Resolve);
}
