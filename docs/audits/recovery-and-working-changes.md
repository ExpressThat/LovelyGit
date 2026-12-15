# Repository recovery and live counts

## Desktop check on 15 December 2026

CMG drove the compiled Windows WebView2 app with an isolated database. The only repository in that database was a disposable checkout with an initial commit on `main`.

1. With the graph visible, rename the checkout outside LovelyGit. The tab stayed selected. Repository commands became unavailable. The recovery panel exposed **Try again** and **Locate folder** by accessible name.
2. Restore the folder at its original path. The alert disappeared, and the graph showed the original commit without a click or focus change. A new file appeared under **Working Changes**.
3. While that panel was open, rename only the checkout’s `.git` directory. The app explained the metadata failure. Restoring the directory brought back the graph with a one-file badge.
4. Reopen **Working Changes** and use Enter on **Refresh working changes**. The count read “1 changed file”. Adding a second untracked file updated the live status to “2 changed files”.
5. Tab from refresh through the section toggle to **Stage all** and **Discard all**. Focus rings remained visible. In a 660 × 685 native window the panel’s content and scroll widths both measured 514 CSS pixels. Escape returned to the graph.

The page-error and error-console checks were clean. The branch hash and both file contents were unchanged after closing the tab. Local evidence includes `artifacts/access-watch-lost.png`, `artifacts/access-watch-metadata-back.png`, `artifacts/access-parts-compact-focus.png` and `artifacts/parts-panel.json`.

## Limits

The Chromium story for **BulkIndexActions** verifies forward and backward tab order. In WebView2, CMG’s Shift+Tab produced a Tab keydown with `shiftKey=false` and `defaultPrevented=false`. It moved forward. Verify reverse navigation with a physical keyboard before signing off that behavior.

The status role and text were checked programmatically. Screen-reader speech, physical drive removal and system-level reduced motion still need separate checks. Restoring an entire disconnected drive may require refocusing the app or choosing **Try again**.
