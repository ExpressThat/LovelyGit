# Backend collection scheduling and shared Git seeds

**Start the Git shell collection early and reuse clean repository seeds** follows `9fd4e988`.

The long Git shell collection was starting late enough to leave most workers idle. In eight earlier Windows TRX reports its first test started 1.3–19.3 seconds into VSTest. In the last of those reports, ordinary parallel work finished at 25.51 s and the shell collection continued until 52.16 s. The exclusive performance collection then ran until 70.37 s.

## Measurements

Each sample below used the official test gate after a clean session check. Times for individual collections are relative to VSTest start. The complete gate also includes the incremental solution build, launch, report and cleanup.

| Local Debug run | Tests | Shell start | Shell end | Isolated start | Complete gate |
| --- | ---: | ---: | ---: | ---: | ---: |
| Prior full run | 1,375 | 19.30 s | 52.16 s | 52.21 s | 79.33 s |
| Default order control 1 | 1,377 | 0.79 s | 26.74 s | 26.77 s | 41.28 s |
| Default order control 2 | 1,377 | 12.08 s | 41.65 s | 41.70 s | 65.43 s |
| Early start, original seeds | 1,377 | 0.75 s | 27.51 s | 27.53 s | 43.22 s |
| Early start and clean seeds 1 | 1,381 | 0.78 s | 24.35 s | 24.37 s | 38.91 s |
| Early start and clean seeds 2 | 1,381 | 0.74 s | 23.81 s | 23.82 s | 37.63 s |

The controls used the same assembly sources as the scheduling trial with the collection orderer registration removed. The default order can already select the shell collection early. The benefit of explicit ordering is avoiding a late start. Other phases varied considerably with the machine. The entire wall-time difference cannot be attributed to scheduling or projected onto slower runners.

## What changed

- xUnit still randomizes the other collections. The 57 Git shell tests remain sequential within their collection. All 167 globally isolated tests started after parallel work completed in both final reports. The worker limit, time budgets and allocation limits are unchanged.
- Shared seeds use Git's empty template option. The local Git installation had 14 sample hooks per default checkout. Each new copy avoids those files and any custom machine hooks. The integration seed writes its test identity directly and saves two configuration processes.
- A divergent remote fixture starts from an exclusive copy of the common seed and rewrites both remote URLs before committing or pushing. This avoids repeating fast-import and reset. Tests verify the original checkout and remote stay independent.
- The bisect tests read the actual indexed blob, symbolic HEAD and branch target directly. This saves three Git launches while retaining Git for the bisect workflow.
- The orderer has a small transient cost proportional to the number of test collections. There are no extra test hosts, retained production caches or new production allocations.

## Rebase and signing fixtures

**Reuse rebase histories and read signing and rebase refs directly** follows `f7d734ed`. Each measurement used the official Windows Debug gate after a clean session check on 15 December 2026. All 1,707 tests passed in each run. The two class columns sum the individual TRX durations of three interactive rebase tests and four signing tests.

| Run | Rebase | Signing | VSTest | Complete gate |
| --- | ---: | ---: | ---: | ---: |
| Before 1 | 5.44 s | 2.25 s | 64.54 s | 73.84 s |
| Before 2 | 5.39 s | 2.27 s | 65.12 s | 72.69 s |
| After 1 | 3.93 s | 1.57 s | 62.61 s | 70.38 s |
| After 2 | 3.51 s | 1.59 s | 63.93 s | 71.61 s |

Two immutable histories cost two extra temporary seed directories until testhost cleanup. Each test still owns a physical copy. Two fast imports and two resets replace nine add/commit pairs. Reading the symbolic HEAD and its loose branch target saves another 11 rebase and six signing commands. Writing SSH settings directly to each disposable checkout saves six config commands. This accounts for 37 fewer direct Git launches in a full run.

Git still performs the rebase, abort, retry, signing and commit operations. Tests inspect the rewritten history, working files, status and signed commit objects. A detached HEAD now fails even when it names the expected commit. No desktop code or performance limits changed in this experiment. The local gate remains above one minute.

## Saved checkout verification

**Keep branch and checkout commands on the selected repository and reference** follows `938e15b6`. Native commit validation uses the paths supplied by the checkout resolver. After reading the commit, the desktop checks the saved identity again before invoking Git. Branch, tag and remote switches use one Git command and no separate ref-list process.

Two full Windows Debug runs on each revision used the same detached checkout test with 500 local branches, 500 remote branches and 500 tags. Service time moved from 88.70 and 88.58 ms to 89.57 and 87.35 ms. Allocations moved from 231,128 bytes both times to 237,160 and 230,992 bytes. This fixture resolves its disposable path directly and excludes the saved-tab database and UI. There is no evidence of a speed gain on that operation.

The checkout service tests now prepare two commits with fast-import and reset, write the two fixture refs directly and inspect HEAD without assertion-side Git processes. Summed TRX duration for the two classes fell from 4.61 and 4.29 s for 14 cases to 3.52 and 3.25 s for 20. Separate saved-tab and remote integration cases added about 7.8 s to the exclusive collection. Complete runs grew from 70.38 and 71.61 s for 1,707 tests to 79.07 and 76.34 s for 1,729.

## Saved checkout database isolation

**Give saved checkout tests private databases and overlap their setup with ordinary tests** follows `350c75ab`. On Windows, the old fixture changed the data-directory environment variable for the whole process. Opening a second fixture and reopening the first attempted to lock the second database. Each fixture now supplies the same private file path to BLite key registration and context construction, including on reopen. Desktop startup keeps the default path.

| Full Debug gate | Tests | VSTest | End to end |
| --- | ---: | ---: | ---: |
| Before 1 | 1,729 | 70.05 s | 79.07 s |
| Before 2 | 1,729 | 68.75 s | 76.34 s |
| After 1 | 1,730 | 56.11 s | 63.77 s |
| After 2 | 1,730 | 57.22 s | 64.73 s |

The 103 tests in the saved-checkout collection run sequentially and share the existing worker pool. They finished 17.68 and 19.50 s into VSTest. The separate Git shell collection finished at 37.58 and 38.30 s. The exclusive performance collection still runs after parallel work. Tests that change process settings remain isolated. Concurrent work can make individual tests slower. Machine load varied during these samples, and the full gate is still above the 60 s goal.

Local branch tests copy one checkout with a tracked file, local config and remote-tracking refs. Push and remote deletion retain the bare repository and updater. Together these changes reduced the sum of the 16 branch and switch tests from 7.68–7.76 s to 5.58–6.06 s. The smaller template costs one initial fast import and reset per testhost, and its files live under the normal owned template root. There are no new application caches or extra test hosts.

## Tag checkout review

**Review and pin the commit before checking out a tag** follows `5c39e467`.

Previously the dialog showed a tag name and Git resolved it during the switch. A moved tag could silently change the destination. The new dialog makes one extra bridge request to show the commit subject and full ID. The native reader accepts the annotation ID from the sidebar or the commit ID from the graph. It checks the target again on confirmation and passes the reviewed commit ID to Git for the switch.

`ReviewingOneTagReadsOnlyTheSelectedTargetAndReturnsItsCommit` uses an exclusive copy with 10,000 local branches, 10,000 remote refs, 10,000 tags and the original branch. It warms a loose and a packed lookup, then reviews `tag-9999` ten times. A full native ref summary on the same checkout provides a control. The previous dialog performed no review, so these figures measure the new work and the cost of an alternative implementation.

| Debug gate | Ten packed reviews | Allocated bytes | One full summary | Allocated bytes |
| --- | ---: | ---: | ---: | ---: |
| 1 | 25.65 ms | 160,472 | 44.38 ms | 11,746,848 |
| 2 | 25.31 ms | 160,552 | 44.00 ms | 11,713,496 |

The service uses `GitHeadReader` for the exact ref and opens a short-lived object store per read. This avoids materializing unrelated refs, retaining a new cache or starting a Git process for review. The packed search can still scan the file. Measurements exclude the saved repository database, bridge, rendering and Git switch. The regression test caps allocation at 1,000,000 bytes for ten reviews and verifies the returned commit. See the [desktop checks](../audits/review-tag-checkout.md) for moved tags and keyboard focus.

## Tag edits

**Protect local and remote tag edits when a saved checkout changes** follows `dcde98e8`.

The old handlers looked up a path before the error handler and rediscovered it for each operation. All four edits now reserve the saved checkout while Git runs. Creation uses the verified paths for the native object read and verifies identity again before Git signs or writes. The extra identity check incurs filesystem and database work. The application retains only the existing busy path for the duration of the operation and starts no additional Git process.

These Windows samples used the official Debug gate. The tag columns sum VSTest durations within each group. They overlap other work. The 19 original service cases exclude five new validation and cancellation cases. The 11 saved-tab cases exercise real commands, lost or replaced folders, lock contention and retry.

| Fixture | Original 19 | Saved 11 | VSTest | Complete gate |
| --- | ---: | ---: | ---: | ---: |
| Prior to change, 1,741 tests | 6.00 s | — | 57.74 s | 67.30 s |
| Prior to change, 1,741 tests | 6.52 s | — | 55.63 s | 63.20 s |
| Full remote seed, 1,757 tests | 6.66 s | 7.07 s | 56.85 s | 66.28 s |
| Full remote seed, 1,757 tests | 5.24 s | 7.97 s | 57.91 s | 65.47 s |
| Single commit seed, 1,757 tests | 4.74 s | 4.18 s | 56.38 s | 65.84 s |
| Single commit seed, 1,757 tests | 5.49 s | 4.35 s | 57.47 s | 65.09 s |

The tag tests share one immutable testhost seed with a working tree and bare origin. Each test gets an independent copy. Including a second updater checkout and eight extra commits slowed the saved tests without exercising another tag outcome. The smaller fixture retains real transfers, separate destinations, signing and the native object check. Assertions read loose and packed tags directly. The reduced total for tag tests did not materially change the full gate, where Git shell tests still finished last among the parallel collections.

## Remote transfers and watcher scheduling

**Overlap watcher checks and trim Git setup in the backend suite** follows `da72b26a`.

Six branch edits with private databases now run with the saved checkout collection. They had occupied 2.08–2.14 s of the exclusive benchmark phase. Bisect reads, input checks, cancellation and remote configuration can run alongside other tests. The nested shell workflows still run sequentially. Allocation and timing tests keep exclusive access to the process.

The first trial left the working tree location suite in random order. In one run it started at 25.30 s and delayed the exclusive phase until 38.66 s. The orderer now starts those waits early. All watcher timeouts, event assertions and cancellation checks are unchanged.

Simple ref transfers use the single-commit bare remote. The diverged fixture imports two independent commits on top of the same files. It records the tracking ref before divergence and imports the unseen commit directly into the bare repository, saving the updater copy and its setup push. A fixture test checks the local parent, stale tracking ref, distinct remote tip, URLs and working files. The push and pull tests still use real Git for rebase, fast-forward rejection and both outcomes of force-with-lease.

| Windows Debug | Watcher start–end | Five transfers | Shell end | VSTest | Complete gate |
| --- | ---: | ---: | ---: | ---: | ---: |
| Before 1 | 1.53–15.62 s | 8.40 s | 37.45 s | 56.38 s | 65.84 s |
| Before 2 | 15.33–28.84 s | 9.69 s | 38.52 s | 57.47 s | 65.09 s |
| Split collections 1 | 1.92–16.09 s | 9.77 s | 36.85 s | 54.23 s | 83.17 s |
| Split collections 2 | 25.30–38.66 s | 9.82 s | 36.76 s | 56.13 s | 64.05 s |
| Final 1 | 1.52–15.83 s | 7.14 s | 35.40 s | 52.98 s | 64.31 s |
| Final 2 | 1.50–15.48 s | 7.61 s | 34.95 s | 51.90 s | 59.37 s |
| Final 3 | 1.52–15.62 s | 7.88 s | 35.20 s | 52.70 s | 60.28 s |

Watcher and shell timestamps are relative to VSTest launch. The five transfer times are summed test durations. All 1,757 cases passed. Comparing TRX names and arguments after accounting for the two class splits found zero missing or additional cases. The wrapper includes build and cleanup, which varied by run. The complete gate can still exceed 60 s and the local measurements do not predict hosted runner times. The fixture changes retain one immutable divergent seed per testhost and require no extra workers or application caches.

## History operations

**Protect history edits and resolve the selected local branch before invoking Git** follows `1d1b1c08`.

Before this change, both merge and rebase advanced the current branch to a tag when the intended local branch had disappeared. The commands now look up exactly `refs/heads/<name>` and pass the resulting commit ID to Git. This adds a native ref read, keeps short names out of Git revision selection and can change the default merge message. Git still handles index changes, conflicts, worktree updates and history writes.

`PreparingMergeAndRebaseReadsOnlyTheSelectedLocalBranch` warms a loose and a packed lookup in a checkout with 10,000 branches, 10,000 remote refs, 10,000 tags and the original branch. Five merge and five rebase requests resolve `branch-9999`. A test runner checks the actual arguments and reports success. The measurements include test checkout resolution and the post-command check. They exclude the saved database, bridge, Git process and rendering. The full native ref summary is a control for the alternative of enumerating all refs. The old command did no such verification.

| Windows Debug | Ten requests | Allocated bytes | One full summary | Allocated bytes |
| --- | ---: | ---: | ---: | ---: |
| 1 | 20.79 ms | 96,176 | 43.38 ms | 11,747,256 |
| 2 | 20.94 ms | 168,416 | 39.49 ms | 11,713,912 |

The exact lookup can scan packed refs but avoids retaining a ref list or starting another Git process. The test caps ten requests at 1,000,000 allocated bytes. For saved checkouts, the existing reservation lasts until Git returns and the checkout is verified again. Status and plan reads reuse the verified paths and recheck without taking a reservation. Continue and Abort read the operation markers twice to catch a different operation of the same kind during the identity check. Interactive rebase writes a small ownership file so recovery can clean up generated files without recursively deleting unrelated notes.

Four merge and cherry-pick conflict tests now copy one immutable divergent history per testhost. Each runs the real operation, resolution or abort in its own copy. In the three prior runs at 1,757 tests their summed durations were 4.69, 4.66 and 3.91 s. At 1,782 tests they took 2.19 and 2.32 s. VSTest took 50.84 and 52.51 s, with complete gates of 62.08 and 60.15 s. The groups overlap and machine load varies. The full gate can still exceed one minute.

## Native status GC counter isolation

**Isolate status GC measurements and synchronize the tab-switch watcher test** follows `f7b8d471`.

The isolated performance collection excludes other tests while counters run. The process still inherits allocations from earlier fixtures. Across successive full runs, the first 1,000-entry status scan allocated 708,344 and 715,592 bytes in 77.1 and 73.4 ms. The second run recorded one generation 2 collection and failed. The process-wide counter alone cannot identify which allocation triggered it.

The fixture now collects, drains pending finalizers and collects again before taking its baseline. These pauses are part of suite time. Production does no extra collection. The first scan still has to return all 1,000 entries in under one second, allocate less than 20 MB and incur zero generation 2 collections. The test neither warms the scan nor disables the collector.

The tab switch test also timed out at 5.32 s. Delivery of a worktree notification can precede the last ref event and its graph timer reset. An already advanced fake clock then leaves the final timer waiting indefinitely. The fixture now publishes each ref by atomic move and waits for the real watcher to arm its graph timer. The fake clock stays fixed for the 12-ref burst. The test checks every 200 ms arm, cancellation on switch, no graph update at 199 ms, one update at 200 ms and no duplicate after another 300 ms. The timer observer and channel live only in the test.

With the stash regression cases in the same working tree, two full Windows runs passed 1,893 tests each. Status took 76.4 and 148.2 ms, allocated 713,272 and 714,408 bytes, and had zero full collections both times. The watcher test took 295 and 315 ms. VSTest took 52.43 and 51.72 s. The full gates with build and cleanup took 68.52 and 61.04 s.

## Saved tabs and prepared checkouts

**Overlap private saved-tab tests and keep prepared checkouts under testhost ownership** follows `4e5867ee`.

The 207 saved-tab cases ran sequentially until 47.13 and 48.30 seconds into VSTest. The shell collection finished about nine seconds earlier. The 72 native command cases now share a second collection that runs alongside the data and Git integrations. Both groups use the existing worker pool. Every test still owns its database and checkout. The new isolation case registers the same path in two stores, removes it in one, adds another tab in the other and checks both after reopening. The nested shell collection remains sequential and process-wide performance checks remain exclusive.

A Windows access error during the simulated remote checkout swap stopped the test before it reached its safety assertions. The test now prepares the second checkout before invoking the command. Only the external fixture rename can retry on Windows access or sharing errors, for at most 70 ms of delays. Both directories are checked before inspecting the command result. The number of Git operations and the checks against writes to the replacement are unchanged.

### Fixture lifetime

Preparing every performance checkout for a filtered run can leave unused copies directly in the temporary directory when the testhost exits. A local count after a run found 5,788 matching folders there without testhost ownership records. Existing folders were left untouched. All prepared copies now share the seed's process-owned parent and have separate writable directories. The ownership regression checks the parent name, process ID and start time. The original layout failed this check.

Filtered gates now create fixtures on demand. Full local gates and the CI performance suite still prepare expensive seeds up front. Use `-PrewarmPerformanceTemplates` for a filtered run that needs the same setup as the performance suite. Unused copies stay under the same cleanup boundary as seeds on interruption. The Windows process-safety suite also checks that stale ownership records cannot stop unrelated processes.

### Windows Debug results

| Run | Tests | Saved data and Git end | Native command end | Shell end | VSTest | Whole gate |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Before 1 | 2,043 | 47.13 s | same group | 38.39 s | 65.98 s | 82.44 s |
| Before 2 | 2,043 | 48.30 s | same group | 38.42 s | 67.18 s | 76.70 s |
| Final 1 | 2,047 | 31.11 s | 23.46 s | 36.47 s | 54.71 s | 64.00 s |
| Final 2 | 2,047 | 30.61 s | 23.89 s | 37.15 s | 55.35 s | 64.76 s |

Group end times are relative to VSTest start. The first baseline failed the 200 ms bisect start limit at 222 ms. It passed at 163 ms on the second baseline and at 154 and 155 ms on the final runs with the same limit. The first baseline included a rebuild. Build and cleanup time varied, and the complete gate still exceeds the 60 s target. Running two database groups at once overlaps their memory and disk use. The number of testhosts, worker limit and timing budgets are unchanged.

An intermediate run also lost the first edit after a repository returned. Commit `4e5867ee` adds three regressions that restore Git metadata during watcher installation. Offline recovery checks newly discovered metadata after installing the relevant watchers, bounded to three stages. Healthy startup continues to use one discovery pass. Neither the failed intermediate watcher run nor the interrupted remote swap is counted as a passing result.

Both final runs passed, and the local CI coverage and performance suites passed 1,948 and 99 tests respectively. The TRX names and arguments matched the full gate, including all original cases. The count of old top-level copy directories remained 5,788 after both suites and both full runs.

## Patch fixtures and offline worktree checks

**Reduce Git launches in patch tests and tolerate transient Windows fixture locks** follows `c35d3ef7`.

The patch tests still create Git commits, check out their parents and run `git apply --check` on the text patches. The binary case still creates the root commit. The test seed now uses the shared empty repository initializer, saving three configuration commands. Eleven commits read the main ref directly. Four edits or deletions of tracked files use one commit command instead of staging separately. Together these remove 18 Git launches with no additional persistent state. Each case still owns a separate writable checkout.

| Windows Debug | Patch tests, summed | VSTest | Complete gate |
| --- | ---: | ---: | ---: |
| Before, 2,265 tests | 6.73 s | 58.15 s | 69.09 s |
| Before, repeat | 6.60 s | 56.04 s | 66.16 s |
| After, 2,282 tests | 4.10 s | 56.36 s | 66.43 s |
| After, repeat | 4.32 s | 55.65 s | 63.43 s |

The eight patch tests overlap other collections. Their summed time savings do not predict total wall time. Both final runs passed and the whole gate still exceeds one minute. No performance limit changed.

An intermediate run failed to move the disposable checkout offline before a remove test could start. Worktree and remote tests now share the same fixture rename helper. It retries Windows errors 5 and 32 with 10, 20 and 40 ms delays only while the source remains and the destination is absent. The command under test runs once. The worktree check verifies the original HEAD in the parked folder before and after the rejected command. Six cases exercise transient and persistent denial, different errors and changed paths.

A separate experiment kept a write handle open across both reads of a 4 MiB bisect log. The original fixture took 0.96–1.00 s. With the handle open the same check took 0.58 s in one run and 1.35 s in another. The change was discarded. The parser and the original closed-file test remain unchanged.
