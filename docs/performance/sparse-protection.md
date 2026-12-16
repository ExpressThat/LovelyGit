# Protecting ignored files during sparse checkout

**Protect ignored files and bind sparse checkout changes to the selected worktree** follows `a1f80901`.

A disposable checkout with tracked files in `src/feature`, `src/other` and `docs` reproduced loss of an ignored `src/feature/dev.local` after selecting only `docs`. Git can remove a whole excluded tracked directory when all remaining files in it are ignored.

Before a cone change, one read-only Git command lists ignored paths with NUL separators, standard exclusion rules and collapsed directories. LovelyGit indexes directory segments from that stream and scans the requested selections once. If a candidate is outside the selection, the native index reader checks whether it is a tracked directory. Required index extensions such as a split or sparse index trigger a Git listing for the complete set of tracked paths. The operation stops on an unreadable list or a potential loss. The check can conservatively reject a directory even when a separate untracked file would keep it on disk.

The saved checkout is reserved throughout. Watcher suppression covers the final identity check and write. Both Git invocations specify the admin directory and worktree. The result is rechecked before and after the native settings read. There is still a window for external changes between inspection and Git. The ignored-file check adds no process to a status read, pattern-mode edit or full restore.

## Windows Debug measurements

| Fixture | Initial implementation | Final two full runs |
| --- | ---: | ---: |
| Two ignored paths against 100,000 cone paths in memory | 33.81 ms / 12,437,464 B | 19.79 and 17.07 ms / 1,192 B each |
| Git listing and native check with a three-file tracked index, one unrelated ignored build directory and 100,000 selections | No safety check at `a1f80901` | 73.83 and 70.62 ms / 221,384 and 221,720 B |

The first row uses per-thread allocation deltas. A set containing a string copy of every selection accounted for most of the original cost. The new structure grows with distinct ignored directory segments. The second row includes Git launch and the native index scan, measured with process-wide managed allocation deltas. It excludes the child process's memory, the subsequent Git write and the UI. It is a cost estimate for that fixture only. Real repositories with many ignored directories can take longer.

Normalizing a separate 100,000-directory draft took 47.95 and 48.28 ms with 6.50 and 6.51 MiB allocated. The 2,126 cases passed in both complete runs. VSTest took 55.58 and 56.11 seconds. Build and cleanup brought the totals to 64.77 and 65.40 seconds, above the one-minute target.
