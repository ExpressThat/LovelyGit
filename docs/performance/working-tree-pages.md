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
