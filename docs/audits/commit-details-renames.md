# Commit Details Rename Audit

## Scope

This pass stayed within historical Commit Details and its file-diff drill-in.
The disposable repository contained two exact renames:

- a short source path moved to a deliberately long destination;
- a deeply nested Unicode source path moved to a different deeply nested
  destination containing an emoji.

The real WebView2 app was inspected at 520x560, 700x560, 900x720, and
1440x900. The file rows, path-only diff, keyboard context menu, tooltip and
accessible identities were checked.

## Result

No production defect was found:

- both old and new paths participate in the row's truncation budget without
  displacing the rename status or line totals;
- the complete `old → new` identity remains available in the tooltip and
  accessible name, including Unicode;
- the selected row remains visually distinct in the desktop split layout;
- an exact rename opens a compact marker-free state explaining that only the
  path changed, rather than an empty or misleading text diff;
- the diff header budgets space independently for both paths and retains the
  visible direction arrow;
- the keyboard context menu opens from the renamed row and operates on the
  destination path.

The existing focused frontend and backend rename regression tests already
cover the same observable contracts, so this audit required no production or
test change.

## Evidence

- `artifacts/commit-details-rename-details-520.png`
- `artifacts/commit-details-rename-details-700.png`
- `artifacts/commit-details-rename-details-900.png`
- `artifacts/commit-details-rename-details-1440.png`
- `artifacts/commit-details-rename-diff-700.png`
- `artifacts/commit-details-rename-unicode-diff-1440.png`
- `artifacts/commit-details-rename-context-menu-1440.png`
- matching accessibility snapshots under `artifacts/`

The lazy context menu and diff drill-in passed the page-error and error-console
gates after interaction.

## Performance

This audit adds no runtime code, requests, effects, observers, listeners,
caches, or bundle bytes. Exact rename detection continues to reuse the native
tree comparison and the Commit Details list remains bounded or virtualized
according to its existing threshold.
