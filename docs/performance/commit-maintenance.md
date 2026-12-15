# Deferred maintenance after a commit

Commit `Keep post-commit maintenance on the original saved checkout` follows `d07ff249`.

Git performs the commit with automatic maintenance disabled for that invocation. LovelyGit queues the automatic check separately so the foreground command can report Git's result immediately.

## Work avoided

Previously the worker waited 500 ms for each queued request and invoked Git once per request. The worker now waits once, drains up to 32 requests and keeps the newest verification for each working folder. The following counts describe work already in the queue when a batch starts.

| Fixture | Previous worker | Current worker |
| --- | --- | --- |
| 20 queued requests for a single unchanged checkout | 20 checks | 1 check |
| Two requests for a checkout whose latest verification reports a changed Git directory | 2 checks | 0 checks |
| A different, healthy checkout in the same batch | 1 check | 1 check |
| One real commit followed by a removed, missing or replaced checkout before the worker starts | 1 check on the old path in each case | 0 checks on that path |

The previous duplicate counts follow from the old per-item loop. The stale-path cases were reproduced with the original code. The current counts are assertions against an injected maintenance runner. They measure avoided process launches, not elapsed time inside Git. The queue still drops the oldest item at capacity. Requests arriving after a batch drains can trigger a later check.

## Costs and limits

Each queued item retains its verified Git paths and a callback for the original saved entry. The bounded queue and current batch each hold at most 32 requests. Before invoking Git the worker checks the saved registration, checkout identity and Git paths. This adds local metadata reads on the background worker. Git runs without a foreground reservation, so an external filesystem change after the check is still possible.

To reproduce, run `scripts/Test-LovelyGitSessionHealth.ps1` then `scripts/Invoke-LovelyGitTestGate.ps1`. See `GitMaintenanceSchedulerTests` for batching, cancellation and worker recovery. `SavedCommitMaintenanceTests` covers the native commit command, queue failure, checkout changes, amend and preview retry.
