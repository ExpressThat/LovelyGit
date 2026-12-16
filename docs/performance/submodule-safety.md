# Protecting local submodule files

Recorded in **Preserve local submodule files and restrict commands to the selected checkout**, following `11549eaa`. Measurements use Windows, .NET 10 and the Debug backend gate.

## Command cost

The old deinitialization ran one forced Git command. It discarded staged, edited, untracked and ignored fixture files and accepted a parent directory or wildcard in place of the selected row. A clean deinitialization now needs two top-level Git invocations. A read-only status in the child checks for local content, then Git handles deinitialization without force. A dirty checkout stops after status. A missing or ambiguous registration is rejected before either process runs.

The status probe disables optional locks, uses the verified child worktree and Git directory and includes ignored files. It consumes output in 4 KiB chunks without retaining a file list. The native reader checks the child index for flags that hide edits and populated nested gitlinks. A required index extension that prevents verification stops removal. The parent index and local definitions are checked before and after preparation. Other submodule actions still use one top-level Git command.

Both folders stay reserved in LovelyGit during the operation. Other programs can still write between checks and Git's own filesystem operations. If Git reports success but files remain, LovelyGit reports the partial result and leaves the folder alone.

## Regression suite

The disposable seed uses a local sibling URL and relative admin links. Each copy has its own parent and child. Editing the tracked `.gitmodules` file on every copy made the clean fixture dirty. The seed now avoids that rewrite and the separate `git submodule absorbgitdirs` setup process.

The saved-tab test and the leftover-file test supply the final command result at the runner boundary. They still inspect the actual checkout, index, child status and files. The ownership test also tries to remove the parent and register the child during the operation. The real Git lifecycle test deinitializes and reinitializes the child. A separate integration test checks Git's refusal with edited `.gitmodules`.

Full runs before and after the fixture and command-runner changes used the same safety checks. Three additional retry cases ran in the final pair. Durations include test setup and filesystem cleanup within each test. Concurrent test durations overlap.

| Test or phase | Before, 2,031 tests | After, 2,034 tests |
| --- | ---: | ---: |
| Saved parent and child reservations | 6.42 / 8.15 s | 1.60 / 0.62 s |
| Files remaining after Git | 5.00 / 5.92 s | 0.33 / 0.32 s |
| Real Git deinitialization and reinitialization | 6.80 / 7.85 s | 6.57 / 7.13 s |
| VSTest | 66.37 / 65.61 s | 61.24 / 62.46 s |
| Full gate with build and cleanup | 75.67 / 74.96 s | 78.48 / 71.79 s |

The one-minute target remains unmet. The saved-checkout collection took 36.96 and 37.88 seconds after the changes, down from 42.06 and 43.03 seconds. Builds and filesystem load varied. The runs show test overhead and provide no desktop latency estimate. For comparison, the real Git lifecycle test took 6.41 and 5.94 seconds before adding removal safeguards.

## Reviewing a checkout before removal

Recorded in **Review the exact submodule checkout and recover safely from stale panel actions**, following `3297fae3`. A current submodule now carries a review ID derived from its checkout and admin directory identities, local branch or detached HEAD, commit and parsed definition. The native reader uses the HEAD read already needed for the row. It adds directory identity lookups and SHA-256 hashing. The ID goes back with the existing command. No extra Git process, bridge round trip or long-lived backend cache is required. Unavailable or mismatched rows cannot authorize a removal.

| Single initialized checkout, 1,500 unrelated refs | Run 1 | Run 2 |
| --- | ---: | ---: |
| Native read before | 10.66 ms / 51,656 B | 10.43 ms / 51,656 B |
| Native read with review | 11.71 ms / 52,728 B | 13.01 ms / 53,136 B |

These are local Debug samples from `NativeSubmoduleReaderPerformanceTests`. The 2,039-test runs took 62.87 and 64.00 seconds in VSTest, 72.30 and 73.37 seconds including build and cleanup. The one-minute target remains open.

Filtering runs over the already loaded rows. An empty query reuses the list. A nonempty query allocates a filtered array without another native request. During development a flex container let the virtualizer mount all 1,000 articles in the large-list story. The list now has its own bounded scroll area. The Chromium story verifies fewer than 20 mounted rows, reaches the last row and filters down to a single match. That test also passed at 390 × 680 with reduced motion.
