using ExpressThat.LovelyGit.Services.Git.CommitGraph.Models;

namespace ExpressThat.LovelyGit.Services.Git.CommitGraph;

internal sealed partial class CommitDetailsService
{
    private readonly object _readsLock = new();
    private readonly Dictionary<DetailsKey, TaskCompletionSource<CommitDetailsResponse?>?> _reads = new();

    private readonly record struct DetailsKey(Guid RepositoryId, string Hash);

    // An uncontended lookup needs only a dictionary entry. Allocate a task
    // only when another reader actually wants to wait for this result.
    private Task<CommitDetailsResponse?>? JoinRead(DetailsKey key)
    {
        lock (_readsLock)
        {
            if (_reads.TryAdd(key, null)) return null;
            var waiting = _reads[key];
            if (waiting == null)
            {
                waiting = new(TaskCreationOptions.RunContinuationsAsynchronously);
                _reads[key] = waiting;
            }
            return waiting.Task;
        }
    }

    private void FinishRead(DetailsKey key, CommitDetailsResponse? result)
    {
        TaskCompletionSource<CommitDetailsResponse?>? waiting;
        lock (_readsLock)
        {
            _reads.Remove(key, out waiting);
        }
        // A failed or cancelled owner publishes no result. Waiters can
        // retry with their own checkout and cancellation token.
        waiting?.TrySetResult(result);
    }
}
