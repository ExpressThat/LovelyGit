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
- Binary, exact-rename, oversized, and no-text results share one compact
  status presentation with a state-specific icon, concise title, and
  explanation. These are successful loaded states rather than request errors,
  and their `status` semantics make that result available to assistive
  technology.
- Missing-final-newline notices remain separate from diff colors. They identify
  the affected side before the line grid without pretending that the missing
  terminator is another source line.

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

The binary state was additionally checked at 700 px and 1440 px. Its card
remains one compact row at both sizes and explicitly distinguishes unsupported
binary rendering from a failed request. The final-newline fixture retains both
line numbers and add/remove colors while announcing only the affected `After`
side.

## Evidence

Screenshots:

- `artifacts/commit-details-diff-final-700.png`
- `artifacts/commit-details-diff-final-900.png`
- `artifacts/commit-details-diff-final-1440.png`
- `artifacts/commit-details-diff-rename-final-1440.png`
- `artifacts/commit-details-diff-deleted-final-1440.png`
- `artifacts/commit-details-binary-final-700.png`
- `artifacts/commit-details-binary-final-1440.png`
- `artifacts/commit-details-rename-state-final-1440.png`
- `artifacts/commit-details-missing-newline-before-900.png`

The fixture and isolated LovelyGit data directory live under `artifacts/`; no
user repository or application database was used. Focused tests cover loading,
retry, naming, filename retention, Escape, and focus restoration. Every native
journey finished with clean page-error and console-error gates.

The root bundle remained 724.55 kB and fell from 231.82 kB to 231.81 kB gzip
between the two production builds. The lazy diff-content chunk grew by 0.39 kB
gzip for the shared status layout and icon references; no per-row components,
observers, retained data, or additional requests were introduced.
