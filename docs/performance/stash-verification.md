# Verifying saved stashes

Commit `Protect stash operations when the checkout or stash list changes`, following `b3da048e`, with the pre-change measurements from `f7b8d471`.

## Where the time goes

| Workflow | Earlier Git commands | Current Git commands |
| --- | --- | --- |
| Save all changes | One push | One push and a native check for stash log growth |
| Save selected files | One push | One push after checking the index, HEAD and working tree |
| Apply or delete | One apply or drop | One apply by object ID or one checked drop |
| Pop or branch | One pop or branch | One apply or branch by object ID, then one checked drop |

The counts refer to Git processes launched directly by LovelyGit. Unsupported index extensions can add a streamed `ls-files` call for a selection. A rejected folder on an ordinary index starts no Git process. The same native scan serves stage, unstage and stash. It sorts byte prefixes for the selected files, reads the index once and visits only the containing trees in HEAD. Memory includes the selected paths and the tree objects being inspected. No second full index or persistent cache is needed.

Pop and branch pay for a second Git launch so the original checkout and stash selector can be checked after restoration. A single numbered Git command gave LovelyGit no opportunity to stop cleanup. The second lookup reuses the native reverse reflog reader with its pooled 8 KiB block. Git still owns all ref and index writes. An external process can still race between the final selector check and Git taking its own locks.

## Windows regression runs

Two complete backend runs on either side using the official test gate. The stash tests use disposable repositories with a tracked text file. The branch case adds a commit after saving. Times include fixture work, verification and concurrent tests, so the ranges describe suite cost and cannot isolate desktop latency.

| Test case | Before, seconds | After, seconds |
| --- | ---: | ---: |
| Selected tracked file | 0.98–1.19 | 0.87–1.15 |
| Apply | 0.715–0.825 | 0.714–1.036 |
| Pop | 0.651–0.715 | 0.727–0.732 |
| Branch | 1.18–1.23 | 1.18–1.23 |
| All tests, excluding build and cleanup | 52.25–54.60 (1,876 tests) | 51.72–52.43 (1,893 tests) |

The two successful Pop samples both took longer than the earlier pair. With just two runs and concurrent Git activity, these observations do not establish a speedup or a precise cost per process. Keep this trade-off visible when profiling slower machines.

The original busy-checkout cases mutated all five fixtures. The original directory case removed an unselected child from disk. The new tests verify no mutation, recovery after a folder replacement, a failed apply, interrupted cleanup, an externally locked ref and an empty save. The lock case restores the work and requires an explicit drop after unlocking. The comparison uses the official Windows backend gate and the test classes in `LovelyGit.Tests/Git/Stashes` and `StashTabBoundaryTests`.
