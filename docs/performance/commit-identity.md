# Commit identity and configuration safety

**Publish commit identity changes together and resolve author profiles on the saved checkout** follows `eaf2ce61`.

## Reading the identity in Working Changes

The reader uses verified worktree paths, the worktree HEAD and the common repository configuration. It reads system, global, included, repository and worktree settings natively. Identity lines support escaped quotes, comments, continuations and author-specific values. Conditional profiles distinguish ordinary wildcards from recursive branch patterns.

The fixture in `NativeGitCommitIdentityReaderPerformanceTests` places one local identity after 10,000 unrelated remotes. It warms the parser once and measures five complete native reads, including path discovery. It uses an isolated home, Windows Debug builds, a stopwatch and process-wide managed allocation deltas. It excludes the saved-tab database lookup, desktop rendering and config edits.

| Run | Five reads | Managed allocations |
| --- | ---: | ---: |
| Original parser, focused | 34.08 ms | 461,320 B |
| Expanded syntax, asynchronous reads, focused | 38.98 ms | 462,200 B |
| Worker for large files, focused | 24.09 and 25.91 ms | 336,920 B each |
| Worker for large files, complete suite | 23.52 and 23.16 ms | 336,920 and 337,456 B |

Files of 64 KiB or more use the existing pooled worker reader. This trades worker occupancy during synchronous disk reads for fewer asynchronous continuations. Small files stay asynchronous. Recheck on a slow network drive before extending the worker path to smaller files. The older desktop timing in the ledger used a different build and was not remeasured here.

## Saving the pair

The two Git config edits operate on a private copy in the same Git directory. Git handles quoting and removal of duplicate keys. The client checks the saved checkout and file identities, hashes the original and prepared contents in pooled 64 KiB chunks, previews the effective identity, then publishes through `config.lock`. Publication needs room for a copy and Git’s transient rewrite. It adds file reads and another native identity lookup. The read timings above do not estimate save latency.

This protects against a failed second field, concurrent configuration updates and replacement checkouts. External changes are still possible between final checks and replacement. If a drive disconnects, the client avoids deleting an unverified file. The [user guide](../commit-identity.md) covers recovery.

Both complete runs passed 2,200 tests. VSTest took 55.69 and 55.56 seconds. Including build and cleanup, the gates took 63.52 and 63.32 seconds and exceeded the one-minute target.

## Refreshing the author summary

**Keep identity edits in their tab and recover safely from uncertain saves** follows `1770090e`.

In the 390 × 680 reduced-motion Storybook run, an offline read followed by a successful reload left the old loading text in the summary while the editor already showed the correct fields. Waiting for the outgoing animation could keep a stale intermediate state visible. The stable status region now replaces its contents immediately. Loaded values retain a 100 ms entrance under normal motion settings. Loading text and reduced-motion updates appear at full opacity. Two consecutive narrow runs passed the recovery journey after removing the exit wait. This measures the visible outcome only. No new end-to-end latency or heap figures were collected.

A synchronous guard blocks additional submissions before React updates the buttons. Leaving the tab invalidates pending replies and prevents old callbacks from sending another edit. The change adds no background polling or Git processes. **Reload identity** requests one native read following an unavailable or uncertain result.

On Windows WebView2, CMG traced the pencil receiving focus after a successful save and losing it as the working tree refreshed. The focused button now stays focusable and rejects interaction until re-enabled. CMG verified focus after saving, cancelling and clearing the override. The disposable repository's HEAD, index and test global configuration were unchanged. The original local config hash returned after clearing. A separate folder move closed an unsaved draft and the restored folder reconnected without applying it.
