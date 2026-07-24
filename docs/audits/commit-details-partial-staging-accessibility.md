# Commit Details Partial-Staging Audit

## Scope

This audit covers only the Commit Details file-diff surface. It used a disposable
repository with one long file path, five modified lines across three hunks, and
both staged and unstaged states. The native WebView2 app was checked at
1440×900, 900×720, and 700×720 in combined and side-by-side layouts.

## Findings

- Every per-line control was announced only as `Stage` or `Unstage`.
- Every hunk control was announced only as `Stage hunk` or `Unstage hunk`.
- Combined replacements rendered the same logical patch action on both the
  deleted and inserted rows.
- The action heading said `Index`, even though the action direction was stage or
  unstage.
- Overlay scrollbars consumed part of the action track and clipped `Unstage` at
  narrower sizes.

## Changes

- A replacement now has one line action, shown on its inserted row. Its payload
  still contains the exact old and new line, so staging semantics are unchanged.
- Line actions identify the operation, change kind, and source line, for example
  `Stage replacement at line 20`.
- Hunk actions identify the operation, starting line, and changed-row count.
- The final column is labelled `Stage` or `Unstage` and reserves five rem so the
  label remains readable beside an overlay scrollbar.
- Hunk actions remain immediately beside the final action column.

## Native Verification

CMG exercised the real LovelyGit WebView2 app and direct Git inspection proved:

- staging replacement line 20 staged only that replacement;
- unstaging replacement line 20 restored all five changes to unstaged;
- staging the first hunk staged only lines 3 and 4;
- unstaging that hunk returned the file to a fully unstaged state;
- combined and side-by-side action headings remained visible at 900 and 700 px;
- accessible controls exposed distinct contextual names;
- page-error and error-console gates remained clean.

Evidence:

- `artifacts/commit-details-partial-stage-after-combined-1440.png`
- `artifacts/commit-details-partial-stage-final-unstage-900.png`
- `artifacts/commit-details-partial-stage-final-unstage-side-by-side-700.png`
- matching `*-a11y.json` accessibility snapshots

## Performance

The change adds no state, listeners, requests, or list traversal. Labels are
computed in constant time for already-rendered controls, while combined
replacements now render one action instead of two. The production root bundle
remains 734.54 kB (234.94 kB gzip); the lazy diff chunk is 41.88 kB
(13.04 kB gzip), approximately +0.49 kB (+0.15 kB gzip) for the contextual
control logic.
