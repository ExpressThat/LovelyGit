# Working tree paging and refresh

Baseline `2aca4a46`. The change is in “Keep working changes on the current snapshot and skip empty staged reads”.

## Native message counts

The Vitest fixtures control the order of native responses. These counts measure requests at the frontend boundary. They do not predict Git process counts or elapsed time on a particular machine.

| Scenario | Before | After |
| --- | --- | --- |
| Open a snapshot with 600 working files and zero staged files | Two page requests. A missing staged response failed the entire load. | One working page. The staged list is empty. |
| Leave a tab before its summary returns, then open a second tab | Five requests including obsolete scans | Three requests across both tabs. Only the second tab starts a scan. |
| Load a wide index with one working and one staged change, then refresh | The cached count allowed a full scan on refresh. | Each load requests the two first pages. Neither requests the full list. |

A count-only status response measures edits. It cannot override the earlier index-size decision. A new watcher event invalidates the summary and bounded file cache so the next load can choose again.

## Ownership and cost

Manual and automatic reads for the same active visit share a promise. Returning to a repository can start a fresh read while an abandoned native request finishes. This trades possible overlap for correct results on slow filesystems. The client discards obsolete responses and skips follow-up requests when ownership has changed. It does not terminate native work already in progress.

The active pager tracks at most one request token per group and one initial load. It retains the previous page until a replacement snapshot passes validation. Partial pages stay out of the shared file cache.

Run `pnpm exec vitest run src/components/WorkingChanges/useWorkingTree` from `LovelyGit/Frontend`. The Storybook scenarios in **Working changes → Working tree paging** exercise 1,001 untracked files, keyboard navigation, refresh and retry.

## Native scan boundary

In a disposable Windows repository with 1,001 untracked text files at the root, Git listed 1,001 paths and the desktop panel previously reported 1,000 even after refresh. The scanner exited its final directory early and returned the truncated result as complete. The native path now checks for one more eligible file before falling back to Git. This may scan additional ignored paths at the boundary and retains at most one extra eligible file during detection.

The preliminary count also declines full preloading above 1,000 missing root entries. A root directory may represent many paths, and ignored entries can overestimate the count. Git supplies the exact count and paged status in that case. Nested overflow still falls back to Git when the root estimate is small.

`WorkingTreeStatusBoundaryTests` checks all paths at exactly 1,000 and 1,001 files. With the fix, CMG verified ranges 1–250 and 1,001–1,001 in the real WebView, including the last file. Cancelling the last page's discard confirmation preserved every file and its contents.

## Native status and ignore rules

Baseline `8879ac49`. The change is in “Reconcile native status with Git and reuse ignore checks within watcher bursts”.

| Fixture | Before | After |
| --- | --- | --- |
| 10,000 calls to match `src/widgets/deep/nested/keep.tmp` against three rules | 2,640,000 bytes | 0 measured bytes |
| 5,000 watcher classifications in one three-level directory with nested-rule detection enabled | 15,120,000 bytes, 679.81 ms | 3,024 bytes, 0.82 ms |

Both fixtures use current-thread allocation counters in Debug on Windows. The watcher comparison measures the first correct implementation in this change against the same checks with one cached parent. The baseline revision lacked nested-rule detection. The timing covers classification only. It excludes OS notification delivery, debounce and the subsequent status scan. The separate Release performance run measured 1.17 ms and 3,024 bytes for the watcher fixture, and zero bytes for the ignore lookup loop. No fixed timing assertion depends on the development machine.

The native walker enumerates each directory once. It keeps rules for the current subtree, evaluates the nearest source and last matching rule first, and prunes excluded directories. Matching an already normalized path uses spans for parent segments and filename checks. Tracking the index no longer builds a second set of every parent path. Watchers remember a single directory decision and discard it on notification, rule changes, renames, suppression or repository switch. A nested rule or checkout defers updates to the debounced scan to avoid speculative rows from ignored paths.

A same-size edit with an ambiguous timestamp now costs a Git status process. The same applies to Gitlinks, intent-to-add, special file types and mandatory index extensions. In the progressive workflow one complete Git response satisfies both phases. Clear native cases still use metadata checks. A nested checkout, unsupported regex or failed directory traversal defers the untracked result to Git. A failed Git command surfaces an error instead of an incomplete success.

Reproduce with `WorkingTreeStatParityTests`, `WorkingTreeIgnoreParityTests`, `WorkingTreeWatcherIgnoreTests`, `GitIgnoreMatcherPerformanceTests` and `WorkingTreeWatcherStartupTests`. The parity fixtures use disposable repositories and Git porcelain output. Include an equal-timestamp edit, a timestamp-only touch, an unborn branch, a split index, a dirty Gitlink, ignore negation and a same-stamp ignore file replacement when revisiting the fast path.

## Editing exact ignore rules

**Protect exact ignore edits and stream rule checks across linked worktrees** follows `c510ab53`. The benchmark measures the native edit service with the disposable checkout resolver. It excludes saved-tab database access, the shared file’s targeted Git status, watcher refreshes and WebView rendering.

`GitIgnoreEditPerformanceTests` warms a small write, then adds `/cache.bin` to a 1,800,000-byte root `.gitignore` containing 100,000 LF-terminated rules. It repeats the action, checks the full file and verifies the duplicate did not add a second line. Allocation is the process-wide managed delta for both calls. The pool may already be warm in the full suite.

| Windows Debug run | Write | Duplicate | Allocated |
| --- | ---: | ---: | ---: |
| Before, focused | 35.49 ms | 24.36 ms | 25,822,328 B |
| With both content checks using stream hashing defaults, focused | 54.89 ms | 10.18 ms | 157,464 B |
| With pooled 64 KiB verification reads, focused | 32.19 ms | 9.74 ms | 157,184 B |
| Full run 1 | 33.15 ms | 9.51 ms | 25,216 B |
| Full run 2 | 35.49 ms | 9.57 ms | 25,216 B |

The pooled scanner compares UTF-8 rule bytes across buffer boundaries. A write now needs a sibling lock file, room for a full copy and extra reads to verify the original and prepared data. This protects against edits with identical timestamps and lengths. A duplicate skips the copy. The gain is clearest in allocation and duplicate checks. Write time on other filesystems can increase. External changes are still possible between the final checks and replacement.

Writes wait only for the same destination. Linked worktrees share the local exclude file. An exact rule normally needs no Git process. When an exception could take priority, a scoped `git check-ignore` resolves the winning rule. A shared edit still requests Git status for just `.gitignore`, using the verified worktree and admin paths.

Both full runs passed 2,162 tests. VSTest took 56.36 and 56.25 seconds. The entire gate took 69.91 and 64.24 seconds including build and cleanup, still above the one-minute target.

## Optimistic ignore benchmark isolation

Recorded in **Isolate the optimistic ignore benchmark from parallel unit tests**, following `5102902a`. On Windows, removing `path-10000.txt` from 20,000 untracked files took 15.65 ms in the parallel unit suite. The test now runs in the existing serial performance project without coverage probes. Both `pnpm test` (1,356 tests) and `pnpm test:performance` (60 tests) passed the original requirements of fewer than 10 ms and exactly 19,999 remaining files.

The five functional cases still run under unit coverage. Both projects use the same fixture builders. This adds one isolated test file and changes no application allocations or runtime code. The measurements show that the budget passed under isolation. They do not establish a speedup in the client.

## Watcher bursts and parallel CI

Recorded in **Speed up watcher bursts and run CI suites in parallel**, following `f7edc818`. The [Windows runner](https://github.com/ExpressThat/LovelyGit/actions/runs/49729853751) took 12.67 ms against a 12 ms limit to move the last 25 of 20,000 untracked files to unstaged. With the extended regression cases enabled, focused Windows runs measured 0.43 ms before and 0.09 ms after. Single samples on different machines do not establish a stable speedup.

Watcher path ordering now matches the ordinal comparison in both the backend and the binary search. A contiguous suffix removal copies the retained prefix directly. The result still holds 19,975 references to existing rows. A destination shared with the previous snapshot is copied once before insertion, trading a temporary array for an immutable prior snapshot. Untouched groups stay shared.

The Test workflow starts two unit shards alongside backend coverage, performance, Storybook and the production build. Benchmarks run sequentially on one separate Windows runner. This trades additional runner minutes and dependency setup for concurrent feedback. A final check named **Backend and frontend** requires all jobs to pass. Frontend and backend coverage and backend performance results have separate artifacts.

The two local shards ran 655 and 641 unit tests, matching the 1,296 unsharded tests. V8 also produces empty coverage maps for unimported files. Directly combining those with executed maps double-counted some generated functions and reported 70.15% function coverage. The merger keeps every executed map and one copy of each wholly unexecuted file. The merged run reported 76.71% functions and the standalone run reported 76.97%. Both included the same 436 source files. The individual shards defer all thresholds to the combined coverage job. `pnpm test:unit:coverage` remains the local standalone check.
