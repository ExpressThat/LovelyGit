# Commit Details: File Diff Audit

## Scope

This follow-up stayed inside the historical commit-details file drill-in. A
disposable repository covered a modified TypeScript file with a long Unicode
path and long lines, a pure rename, a deletion, and a newly added file.

The real WebView2 app was checked at 700×900, 900×900, and 1440×1000. Both
side-by-side source panes, the responsive toolbar, horizontal diff scrolling,
the persistent commit-details panel, rename-only messaging, deletion colors,
keyboard return, and captured page/console diagnostics were inspected.

## Decisions

- The file header now treats the folder and filename as separate flex regions.
  The folder yields space first, so compact layouts retain the meaningful
  filename instead of showing only the beginning of a long path. The complete
  path remains available as the title and accessible region name.
- At 900 px and below, the existing icon-only toolbar remains the right
  density trade-off. Every action keeps its visible tooltip, accessible name,
  pressed state, and full-size hit target; the controls do not become a
  horizontal toolbar scrollbar.
- Loading is an announced status. A request failure is an alert with an
  in-place Retry action, so users do not have to close and reopen the file.
- Opening a file moves keyboard focus to Close diff. Escape returns to the
  originating changed-file row, preserving a predictable drill-in/back-out
  relationship.
- Existing semantic add/remove colors, syntax sections, line numbers, view
  modes, wrapping, whitespace control, context control, and horizontal source
  scrolling were preserved.

## Visual Results

At 700 px the filename remains visible alongside a shortened folder prefix,
all seven display controls fit in a single icon toolbar row, and each
side-by-side source pane retains line numbers and its own horizontal range
control. The 900 px layout provides wider source columns without increasing
toolbar height.

At 1440 px the toolbar restores descriptive labels and the commit-details
overview remains visible beside the diff. Pure renames show the full old and
new identities with an explicit unchanged-content message. Deleted files keep
their source lines and removal colors while the new side remains empty.

## Evidence

Screenshots:

- `artifacts/commit-details-diff-final-700.png`
- `artifacts/commit-details-diff-final-900.png`
- `artifacts/commit-details-diff-final-1440.png`
- `artifacts/commit-details-diff-rename-final-1440.png`
- `artifacts/commit-details-diff-deleted-final-1440.png`

The fixture and isolated LovelyGit data directory live under `artifacts/`; no
user repository or application database was used. Focused tests cover loading,
retry, naming, filename retention, Escape, and focus restoration. Every native
journey finished with clean page-error and console-error gates.
