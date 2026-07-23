# Commit Details: History Audit

## Scope

This iteration stayed inside historical commit details. The disposable fixture
covered a 2,004-file commit, a long multiline message with Unicode and an
uninterrupted token, 19 long branch/tag refs, binary and Unicode paths, a
two-parent merge, and an empty commit.

The real WebView2 app was checked at 1440×900, 900×720, and 700×560. Loading,
initial failure, refresh failure, reference expansion/filtering, and collection
semantics also have focused frontend coverage.

## Decisions

- Compact details use 12 px padding and spacing, while desktop keeps 16 px.
  Long messages keep their own scrollbar and use a 144 px compact cap instead
  of pushing changed files out of the viewport.
- Compact reference previews show one constrained ref plus an exact `+N more`
  action. Desktop retains the existing three-ref preview. Expanding either
  view exposes the complete searchable virtual list.
- Changed files and expanded refs use semantic lists with `aria-posinset` and
  `aria-setsize`. Virtualization remains bounded, but assistive technology can
  understand each mounted item's position in the complete collection.
- Initial loading is an announced status. Initial and refresh failures are
  alerts, and an initial failure now has a Retry action rather than becoming a
  dead end.
- Commit-detail file actions support both Shift+F10 and the Context Menu key.
  Focus enters the first enabled action and returns to the file row on Escape.
  Pointer right-click behavior remains unchanged.

## Visual Results

At 700×560, the first changed-file row is visible without scrolling despite
the maximum fixture's long message and refs. At 900×720, four file rows are
visible. At 1440×900, the side panel preserves its richer message and
three-reference preview.

Merge-parent selection remains legible and reports its selected parent through
`aria-pressed`. The empty commit presents zero statistics and the explicit
“No files changed against this parent” state.

## Performance And Evidence

The 2,004-file list retains the existing virtual window; semantic `ul`/`li`
elements replace existing containers rather than increasing the virtual row
count. The compact ref treatment does not load or mount the expanded list.
The root bundle moved from 722.74 kB / 231.13 kB gzip to 724.55 kB /
231.83 kB gzip; the 0.70 kB gzip increase adds retry and keyboard-menu
accessibility without increasing the bounded changed-file or ref windows.

Screenshots and accessibility snapshots are stored under
`artifacts/commit-details-a11y-*`. The fixture lives under `artifacts/` and no
user repository was used. The final gates passed 896 frontend tests and 1,130
backend tests, the production build, Biome, and the file-length check.
