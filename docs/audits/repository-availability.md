# Recovering an unavailable repository

A saved path can become unreachable between launches, while switching tabs, or during a command. The selected tab stays visible. The graph, details, working tree and repository-specific commands require a successful native root check.

## Behavior

- A saved checkout can return with its entire project folder. LovelyGit watches the next missing folder name from the closest accessible parent. It follows restored directories down to the checkout, including missing paths to linked Git metadata.
- If no watch can cover a missing directory, the selected tab checks for recovery after 2, 4, 8, 16 and then 30 seconds between attempts. The next check waits for the previous one to finish. Changing tabs stops the retries. Refocusing the window or using **Try again** still requests a fresh check.
- Opening a tab checks only that repository. Regaining focus or receiving a failed repository command triggers a fresh check. The client coalesces overlapping checks and ignores results for abandoned tabs.
- Native discovery follows a worktree's `.git` pointer and `commondir`. The shared object directory must exist. A branch name in HEAD must be valid, even before the first commit. A detached ID must match the shared repository's SHA-1 or SHA-256 format. This check does not traverse history or verify individual objects.
- If HEAD becomes unreadable or malformed, the tab keeps its saved path and waits for repair. LovelyGit never writes replacement metadata. Restoring HEAD or correcting an incompatible object format in the shared config lets the tab reopen automatically when the filesystem reports the change.
- A failed check clears the affected graph and working-tree caches. Users can retry the saved path, leave it saved and open another repository, or confirm removal of the registration.
- Git commands launched with a working directory set a discovery ceiling at its parent. A disposable nested-folder test reproduced a successful `git add` into the parent before the change. With the ceiling in place Git refuses the command and the parent's index stays byte-identical.

## Drive notification tests

`UnavailableVolumeTests` uses a virtual clock and disposable folders. It simulates denied filesystem notifications, an inaccessible linked admin directory, a failed check and a slow check that finishes after leaving the tab. An empty folder at the saved path keeps the tab unavailable. A valid repository reactivates file notifications. A manual retry or an available parent watch stops the fallback timer.

`WorkingTreeLocationTests.LosingTheLastParentWatchStartsRecoveryAndReattachesOnReturn` injects a watcher error after selection and verifies a real directory move after the watch is restored. These tests simulate the drive failure. They do not disconnect physical disks or network shares.

## Desktop evidence

CMG exercised a visible 900 × 680 Windows WebView2 window, an isolated app database and an exclusively owned temporary repository. The test initialized Harbor with one commit, stopped the tracked app, renamed the directory, and relaunched with its saved tab selected.

1. The recovery panel showed the original path. Search and Working Changes were disabled. A failed retry kept recovery available. Cancelling removal preserved the saved entry.
2. Restoring the folder and choosing **Try again** brought back the original branch and commit. Working Changes was enabled.
3. After a second move, leaving and reselecting the tab showed recovery again. **Open another repository** returned to New Tab. Confirming removal left no tabs for the fixture. Direct checks found an unchanged HEAD and clean working tree at its moved location.

CMG reported no captured page errors or error-level console messages. Local evidence is in `artifacts/access-{open,offline,restored,confirm,removed}.png` and `artifacts/access-offline.json`. The production entry bundle measured 744.31 kB or 238.30 kB gzip, up from the previous 740.26 kB or 237.00 kB gzip.

### Missing ancestors and damaged HEAD

CMG also exercised an isolated checkout in the 1350 × 940 Windows desktop app. Replacing HEAD with an invalid symbolic reference hid the old commit graph, disabled search and showed the error. Restoring the original bytes brought the same branch and commit back without a retry. A second launch with the two folders above the checkout missing showed the saved path. Restoring both in a single directory rename reopened the tab and enabled search automatically.

The local screenshots are `artifacts/access-wa-hr-damaged.png`, `artifacts/access-wa-hr-moved.png` and `artifacts/access-wa-hr-return.png`. CMG captured no page or error-console failures. The checkout was clean, HEAD matched the original backup and `git fsck --full` passed. Other operating systems and disconnected network volumes still need separate verification.

## Command palette on a small window

At 700 × 560 the ordinary command list extended past the bottom of the WebView. With no available repository, the enabled New Tab command was outside the viewport. The list now limits its height and brings the active command into view while keeping focus in the input. CMG verified Arrow Up, the visibility of Open New Tab, Enter, and the resulting New Tab view with clean diagnostics. See `artifacts/access-palette-before.png`, `artifacts/access-palette-after.png`, and `artifacts/access-palette.json`.
