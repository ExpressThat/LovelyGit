# Commit Details: Working-Tree Diff Audit

## Scope

This iteration stayed inside the commit-details workspace: the Working Changes
panel, its staged and unstaged file lists, and the file-diff drill-in. The
fixture contained both lists at once, long Unicode paths, an exact staged
rename, a binary file, and a file without a final newline.

The real WebView2 app was checked at 1440×900, 900×720, and 700×560. At compact
widths, Working Changes and its diff correctly occupy the workspace rather
than competing with the commit graph.

## Decisions

- Constrain every file-row trigger to the available width. Full paths remain
  available through the visible label's title and accessible name; horizontal
  scrolling is never required to identify a file.
- Show an exact working-tree rename as `old → new`, and read the staged source
  from the old HEAD path. This avoids presenting unchanged content as a newly
  added file.
- Disable partial line and hunk index actions whenever path identity changed.
  Whole-file stage and unstage remain available, while the unsafe destination-
  only patch path is withheld.
- Treat the loaded diff payload as authoritative for binary state. Summary
  scanning may not classify binary content before the user opens it.
- Hide text layout, context, wrapping, and whitespace controls for binary
  content because those controls cannot affect the displayed result.
- Derive missing-final-newline state directly from the final source byte.
  Before and After notices remain outside the red/green diff-color semantics.
- Keep a failed diff in place with an explicit Retry action. A retry starts a
  fresh native read without closing Working Changes or losing its list state.

## Evidence

Screenshots are stored under `artifacts/working-tree-details-*` for the full
list plus binary, rename, and missing-newline states at all three sizes.
Accessibility snapshots cover the large list and smallest diff. The final
native WebView2 diagnostic gate reported zero page errors and zero error-level
console entries.

The fixture repository was purpose-built under `artifacts/`; LovelyGit and
other user repositories were not used for Git workflow testing.

## Dense List Follow-up

The staged/unstaged layout was rechecked with 110 simultaneous changes and
with a merge-in-progress fixture containing one conflict, 46 unstaged files,
and 30 staged files. The panel now uses 28 px virtual rows, 24 px bulk
controls, tighter section headers, and 8 px panel spacing. Both independently
scrollable lists remain visible at 700×560 even while the conflict summary and
repository-operation controls are present.

The saved details-panel width is now a preferred flex basis rather than an
unshrinkable width. A wide saved panel therefore yields space when the refs
sidebar is also open instead of clipping its right edge and actions.

Native screenshots are stored as `artifacts/commit-details-density-*` and
`artifacts/commit-details-conflict-*` for 1440×900, 900×720, and 700×560.
Large and compact accessibility snapshots accompany them. Both final native
diagnostic gates reported zero page errors and zero error-level console
entries.
