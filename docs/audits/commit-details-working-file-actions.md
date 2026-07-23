# Commit Details Working-File Actions Audit

## Scope

This iteration covers only per-file actions in the Working Changes side of commit
details. It does not change the graph, refs, repository tabs, or new-tab surfaces.

The native WebView2 app was exercised at 700, 900, 1250, and 1440 pixel window
widths against the disposable repository at
`artifacts/commit-details-diff-fixture`. The fixture included:

- dense staged and unstaged lists;
- tracked modifications and staged additions;
- an untracked file;
- a staged rename with unusually long old and new paths.

## Decisions

- Working-tree rows support both the Context Menu key and Shift+F10, matching
  historical commit-file rows.
- A keyboard-opened menu focuses its first enabled action. Escape returns focus to
  the originating file row, so keyboard users do not lose their list position.
- Selecting an action may move focus into a dialog; menu cleanup must not steal it
  back. Focus restoration therefore applies only to Escape dismissal.
- Rename rows and their action-menu accessible name retain the complete
  `old path → new path` identity.
- History and HEAD blame for a pending rename target the old path, because that is
  the path that exists in HEAD. The working-tree diff continues to use the full
  rename identity.
- Untracked files expose the two ignore actions and History, but not HEAD blame.
  Added files likewise omit HEAD blame.

## Native Verification

- Pointer and keyboard menus were opened on long untracked, modified, staged-added,
  and renamed files.
- File History and HEAD Blame were opened from the renamed row and showed the
  pre-rename path. Escape returned to the exact row.
- `Ignore exact path locally` was executed against the disposable untracked file.
  Git confirmed the `.git/info/exclude` match, the row disappeared after refresh,
  and the fixture was restored afterwards.
- Dialog and context-menu accessibility snapshots expose named `dialog`, `menu`,
  and `menuitem` roles.
- Page-error and error-console gates remained clean.

Evidence:

- `artifacts/commit-details-working-file-menu-context-key-700.png`
- `artifacts/commit-details-working-file-history-untracked-700.png`
- `artifacts/commit-details-working-file-blame-700.png`
- `artifacts/commit-details-working-file-ignore-local-700.png`
- `artifacts/commit-details-working-file-menu-900.png`
- `artifacts/commit-details-working-file-menu-1250.png`
- `artifacts/commit-details-working-file-rename-menu-1440.png`
- `artifacts/commit-details-working-file-rename-history-1440.png`
- `artifacts/commit-details-working-file-rename-blame-1440.png`

## Performance

The change adds no polling, repository scan, list traversal, or retained per-row
state. The rename path decision is a constant-time property fallback, and keyboard
focus bookkeeping exists only while a context menu is used. Dense lists retain
their existing rendering and scrolling behavior.
