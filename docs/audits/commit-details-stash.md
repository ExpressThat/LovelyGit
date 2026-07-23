# Commit Details: Stash Workflow Audit

## Scope

This iteration stayed inside Working Changes and its stash workflow. A
purpose-built repository under `artifacts/` supplied simultaneous staged,
unstaged, and untracked changes, two saved stashes, long paths, long Unicode
messages, and a stashed untracked file. LovelyGit and other user repositories
were not used.

The real WebView2 app was checked at 700×560, 900×700, 1250×800, and
1440×1000 physical pixels with 125% Windows display scaling.

## Findings And Decisions

- Repeated Inspect, Branch, Apply, and Pop buttons now include the exact stash
  selector in their accessible name and tooltip. Visible labels remain compact.
- Branch-recovery and inspection headers preserve the full truncated stash
  message in a native tooltip.
- Closing Branch, Inspect, or Delete restores focus to the exact action that
  opened the nested dialog, not the outer Stash trigger.
- The inspection workspace stacks its file list above the preview below 960
  CSS pixels. At wider sizes it uses the efficient file-list/sidebar layout.
- Both responsive modes explicitly permit their grid tracks to shrink. This
  prevents a selected diff from programmatically scrolling the whole dialog
  sideways while preserving the diff's own horizontal scrollbar.
- Existing stash-list and inspection-file virtualization remain unchanged.

## Evidence

- `artifacts/commit-details-dense-700.png`
- `artifacts/commit-details-dense-900.png`
- `artifacts/commit-details-dense-1250.png`
- `artifacts/commit-details-dense-1440.png`
- `artifacts/commit-details-stash-manager-after-700.png`
- `artifacts/commit-details-stash-manager-900.png`
- `artifacts/commit-details-stash-inspection-diff-fixed-700.png`
- `artifacts/commit-details-stash-inspection-900.png`
- `artifacts/commit-details-stash-inspection-1250.png`
- `artifacts/commit-details-stash-inspection-diff-1440.png`

The compact selected-diff modal was measured at equal 522-pixel scroll and
client widths with zero outer horizontal offset after the fix. Final native
page-error and error-console gates were clean.

## Performance

The responsive change is CSS-only and adds no listeners, observers, timers,
or row work. Saved stashes and inspection files retain their bounded virtual
windows. The root production bundle remains 726.39 kB / 232.57 kB gzip; the
lazy Stash chunk is 32.16 kB / 11.49 kB gzip.
