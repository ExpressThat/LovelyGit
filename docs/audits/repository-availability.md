# Recovering an unavailable repository

A saved path can become unreachable between launches, while switching tabs, or during a command. The selected tab stays visible. The graph, details, working tree and repository-specific commands require a successful native root check.

## Behavior

- A saved checkout can return with its entire project folder. LovelyGit watches the next missing folder name from the closest accessible parent. It follows restored directories down to the checkout, including missing paths to linked Git metadata. If the drive itself is unavailable or the filesystem cannot report changes, refocus the window or use **Try again** after reconnecting it.
- Opening a tab checks only that repository. Regaining focus or receiving a failed repository command triggers a fresh check. The client coalesces overlapping checks and ignores results for abandoned tabs.
- Native discovery follows a worktree's `.git` pointer and `commondir`. It checks the worktree's HEAD and the shared object directory. This is an availability check, not an integrity scan.
- A failed check clears the affected graph and working-tree caches. Users can retry the saved path, leave it saved and open another repository, or confirm removal of the registration.
- Git commands launched with a working directory set a discovery ceiling at its parent. A disposable nested-folder test reproduced a successful `git add` into the parent before the change. With the ceiling in place Git refuses the command and the parent's index stays byte-identical.

## Desktop evidence

CMG exercised a visible 900 × 680 Windows WebView2 window, an isolated app database and an exclusively owned temporary repository. The test initialized Harbor with one commit, stopped the tracked app, renamed the directory, and relaunched with its saved tab selected.

1. The recovery panel showed the original path. Search and Working Changes were disabled. A failed retry kept recovery available. Cancelling removal preserved the saved entry.
2. Restoring the folder and choosing **Try again** brought back the original branch and commit. Working Changes was enabled.
3. After a second move, leaving and reselecting the tab showed recovery again. **Open another repository** returned to New Tab. Confirming removal left no tabs for the fixture. Direct checks found an unchanged HEAD and clean working tree at its moved location.

CMG reported no captured page errors or error-level console messages. Local evidence is in `artifacts/access-{open,offline,restored,confirm,removed}.png` and `artifacts/access-offline.json`. The production entry bundle measured 744.31 kB or 238.30 kB gzip, up from the previous 740.26 kB or 237.00 kB gzip.

The recovery check covers one window size. Compact recovery layouts, other operating systems, network drive latency, and comparison against other clients still need separate verification.

## Command palette on a small window

At 700 × 560 the ordinary command list extended past the bottom of the WebView. With no available repository, the enabled New Tab command was outside the viewport. The list now limits its height and brings the active command into view while keeping focus in the input. CMG verified Arrow Up, the visibility of Open New Tab, Enter, and the resulting New Tab view with clean diagnostics. See `artifacts/access-palette-before.png`, `artifacts/access-palette-after.png`, and `artifacts/access-palette.json`.
