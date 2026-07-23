# Commit Details: Repository Operations Audit

## Scope

This iteration stayed inside Working Changes and its active-operation banner.
The disposable `artifacts/commit-details-diff-fixture` repository supplied
real merge, rebase, cherry-pick, and revert conflicts using an exceptionally
long branch name and file path. LovelyGit and user repositories were not used.

The real WebView2 app was checked at 700×560, 900×700, 1250×800, and
1440×1000 physical pixels with 125% Windows display scaling.

## Findings

Merge and rebase states rendered correctly, kept their conflict list visible,
disabled Continue until resolution, and preserved independently scrollable
staged and unstaged sections. The compact abort confirmation fit without
clipping and returned focus to its exact trigger.

A real cherry-pick uncovered a stale-state defect. The banner previously
re-read operation metadata only when the changed-file count changed. Replacing
one conflicted operation with another one-file conflict therefore left the
banner absent or stale until Working Changes was closed and reopened.

The accessibility snapshot also exposed generic Abort and Continue names, no
live status announcement, and errors that were not announced as alerts.

## Decisions

- Re-read operation metadata whenever an authoritative working-tree response
  changes, even when its total count is identical.
- Keep the native operation check in the existing refresh path. No polling,
  timers, observers, or Git process launches were added.
- Announce the asynchronously discovered operation through a named status.
- Give Abort and Continue operation-specific accessible names and tooltips.
- Preserve full conflict guidance in a tooltip when the compact banner must
  truncate it.
- Announce operation failures as alerts while leaving retry actions available.
- Keep the existing compact visual labels and layout; added semantics do not
  consume more panel space.

## Native Workflow Results

- Merge conflict: abort confirmation and actual abort succeeded.
- Rebase conflict: Continue stayed disabled, became enabled after staging, and
  completed the real rebase.
- Cherry-pick conflict: correctly displayed after a native remount.
- Same-count transition: an active one-file cherry-pick was replaced directly
  by a one-file revert. One Refresh immediately changed the status to
  `Revert in progress`, proving the stale-count regression is fixed.
- Revert conflict: actual abort succeeded and restored the clean branch.

## Evidence

- `artifacts/commit-details-operation-merge-after-700.png`
- `artifacts/commit-details-operation-abort-before-700.png`
- `artifacts/commit-details-operation-rebase-after-700.png`
- `artifacts/commit-details-operation-cherry-pick-fixed-700.png`
- `artifacts/commit-details-operation-same-count-revert-fixed-700.png`
- `artifacts/commit-details-operation-revert-900.png`
- `artifacts/commit-details-operation-revert-1250.png`
- `artifacts/commit-details-operation-revert-1440.png`
- `artifacts/commit-details-operation-revert-1440-accessibility.json`

The final native page-error and error-console gates were clean.

## Performance

The root production bundle remains 726.39 kB / 232.58 kB gzip. The lazy
Working Changes chunk moved from 51.53 kB / 16.35 kB gzip to 52.82 kB /
16.88 kB gzip for the operation semantics and refresh correction. Runtime
cost is one existing in-process metadata read per authoritative status refresh;
there is no background work, polling, or extra Git CLI process.
