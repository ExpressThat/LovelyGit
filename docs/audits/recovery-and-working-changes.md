# Repository recovery and live counts

## Desktop check on 15 December 2026

CMG drove the compiled Windows WebView2 app with an isolated database. The only repository in that database was a disposable checkout with an initial commit on `main`.

1. With the graph visible, rename the checkout outside LovelyGit. The tab stayed selected. Repository commands became unavailable. The recovery panel exposed **Try again** and **Locate folder** by accessible name.
2. Restore the folder at its original path. The alert disappeared, and the graph showed the original commit without a click or focus change. A new file appeared under **Working Changes**.
3. While that panel was open, rename only the checkout’s `.git` directory. The app explained the metadata failure. Restoring the directory brought back the graph with a one-file badge.
4. Reopen **Working Changes** and use Enter on **Refresh working changes**. The count read “1 changed file”. Adding a second untracked file updated the live status to “2 changed files”.
5. Tab from refresh through the section toggle to **Stage all** and **Discard all**. Focus rings remained visible. In a 660 × 685 native window the panel’s content and scroll widths both measured 514 CSS pixels. Escape returned to the graph.

The page-error and error-console checks were clean. The branch hash and both file contents were unchanged after closing the tab. Local evidence includes `artifacts/access-watch-lost.png`, `artifacts/access-watch-metadata-back.png`, `artifacts/access-parts-compact-focus.png` and `artifacts/parts-panel.json`.

## Session drafts and amend safety

A regular commit message is kept in the WebView’s memory for the saved repository ID. No draft text is persisted to a file, Git config or browser storage. Successful removal of the tab releases it. If a folder is reconnected at a new path, verify the selected project before committing a recovered draft.

The last edited amend message is kept separately and associated with the hash from the native HEAD preview. Reopening the panel never enables amend on its own. The backend compares the full preview hash with the current worktree HEAD before invoking Git. A mismatch rejects the operation before staging or committing anything. The comparison is a preflight check. A separate Git process can still move HEAD between this check and Git starting.

CMG exercised this workflow in a separate disposable checkout with a 1240 × 1040 native window.

- Expanding the composer focused the title, Tab moved to the body, and collapsing restored focus. The collapsed button showed **Draft** without displaying message text.
- Renaming the checkout away and back while the panel was open showed the recovery view, then restored the graph. Both fields matched their previous values after reopening Working Changes.
- A separate Git commit advanced HEAD after the preview. Submitting the stale amend left the new branch hash and index checksum unchanged. The alert explained the recovery action and the edited text remained.
- Toggling Amend off restored the regular draft. Toggling it on again loaded the new subject. A successful amend preserved the ordinary draft. Staging a new file and committing that draft cleared both fields and removed the badge. The branch reflog, commit message file and graph agreed.
- At 554 CSS pixels in a 710 × 708 window the composer fit horizontally. Scrolling revealed the action row. Collapse returned focus and Escape dismissed the panel. CMG requested reduced motion. Screenshots include `artifacts/access-draft-narrow-badge.png` and `artifacts/access-draft-actions.png`.
- The composer keyboard tests passed in Vitest. In WebView2 the CMG Enter and Space sequences sent key events with empty codes and produced no button click. Pointer activation and focus transfer were verified in WebView2. Physical keyboard activation still needs checking.
- The final page-error and error-console checks were clean. Local evidence includes `artifacts/access-draft-badge.png`, `artifacts/access-draft-return.png`, `artifacts/access-draft-stale.png`, `artifacts/draft-stale.json` and `artifacts/access-draft-final.png`.

## Closing a saved repository with a draft

The tab name and close action are separate buttons. In the 15 December desktop check, CMG drove an isolated WebView2 session with disposable repositories. The narrower run had a 570 × 610 CSS viewport, a device pixel ratio of 1.25 and a page-side reduced-motion override.

- **No draft** — The close button kept focus while showing **Sure?**. Escape cancelled it. Confirming removal of the last tab focused **Open new tab**.
- **Unsent draft** — The named alert dialog focused **Keep repository**. Tab moved to **Discard draft and remove**. Escape restored focus to the close button. Opening it again and confirming removed the saved entry. The dialog fit without horizontal scrolling.
- **Recent repositories** — With focus on **Open new tab**, right-click a recent row and choose **Remove from LovelyGit…**. Cancelling initially returned focus to the plus button. With an explicit dialog return target, focus went back to the row. Reopening the repository showed the original title and body. Confirming from the context menu removed the entry.
- **Unavailable folder** — Renaming the checkout brought up recovery. **Remove entry** showed the draft warning and focused **Cancel**. Cancelling restored focus to **Remove entry**. Confirming removal while offline succeeded. Restoring the directory left the saved list empty.

The branch hashes and index checksums were unchanged. The page-error and error-console gates passed. Local evidence includes `artifacts/access-close-confirm.png`, `artifacts/access-close-recent.png`, `artifacts/access-close-offline.png` and `artifacts/close-tab-alert.json`.

Vitest also covers late selection changes, stale approval, duplicate removal, pending commits, failed removal and retry. Storybook exercises the offscreen end of a 1,000-repository strip. These tests cover removing saved entries. Git worktree deletion is a separate operation.

## Working Changes notifications

In a narrow window the old bottom-right notification covered the composer. A Chromium story reproduced this with hit tests near both ends and the centre of the expand button. The same checks now cover **Commit** and **Undo last commit** while a staging notice is visible.

The desktop run used CMG in a visible 730 × 808 WebView2 window with a 570 × 610 CSS viewport, an isolated database and one disposable repository. The following checks passed.

1. Unstage a file, then hover over the result for 4.4 seconds. The notice stayed visible beyond its four-second timeout. Expanding the composer still focused the title field. See `artifacts/access-toast-hover.png`.
2. Stage the file with a draft in the editor. Focus **Dismiss notification**. After 4.4 seconds the message still had focus. Escape dismissed it and left the panel open. When the previous control was unavailable, focus returned to **Close working changes**. Tab away from a new notice and its timeout resumes.
3. Open the staged file diff while the message is visible. Exactly one notification moved out of the hidden panel and returned below its title on closing the diff. The check passed both before and after requesting reduced motion. See `artifacts/access-toast-diff-native.png` and `artifacts/access-toast-return-reduced.png`.
4. Stage again and click **Commit** before the message expires. The title cleared and the panel reported zero changed files. The commit message file, reflog, branch ref and graph agreed. See `artifacts/access-toast-final-ready.png`, `artifacts/access-toast-committed.png` and `artifacts/access-toast-graph.png`.

The final desktop run had no captured page or console errors. During development, the emulated media query exposed a valid `matches` value but calling its event listener method threw `Illegal invocation`. The app now checks the query on window resize only while a file diff can cover the panel. A unit test simulates that failure. At 125% CSS zoom the editor needed vertical scrolling and fit horizontally. CSS zoom and page-side media emulation do not establish OS-level accessibility behavior.

## Linked worktree removal

CMG exercised the sidebar context menu in two visible, isolated WebView2 sessions. Git created a disposable linked checkout using `worktree add --relative-paths`. Both of its Git pointers were relative. LovelyGit resolved the folder from the worktree metadata, opened it in its own tab and displayed the untracked marker file.

1. Enter a commit title and body in the linked tab. From the main checkout, right-click the linked row and choose **Remove worktree…**. **Keep worktree** received focus. Checking force alone left removal disabled. Escape retained both tabs, both fields and the marker file.
2. Approve draft discard and request ordinary removal. Git refused the dirty checkout. The rebuilt dialog displayed one inline alert, re-enabled the controls and retained the file. Cancellation returned focus to the invoking row. The dialog fit horizontally at 125% CSS zoom.
3. Change the linked checkout's branch externally after opening the confirmation. Force removal was rejected. Both branch refs, both tabs and the marker file remained. The marker checksum and the main index checksum matched their original values.
4. Switch back to the reviewed branch, reopen the app and enter the draft again. Reproduce the dirty checkout error, approve force separately and retry. Git removed the linked folder and its administrative metadata. The linked tab disappeared. The main tab remained selected, the main index stayed byte-identical and all three branches still pointed at the initial commit.

Both sessions passed page-error and error-console checks. Local evidence includes `artifacts/access-wt-review.png`, `artifacts/access-wt-stale.png`, `artifacts/access-wt-focus.png`, `artifacts/access-wt-retry.png`, `artifacts/access-wt-after.png` and `artifacts/wt-dialog.json`.

The native reservation coordinates commits, worktree removal and saved-tab changes for the same normalized path within this app process. The HEAD check compares a symbolic branch name or the exact detached commit ID. It does not detect a new commit on the same branch. External Git processes can also change the checkout after preflight. Git remains responsible for the actual deletion and its dirty-checkout rules.

## Return to the primary checkout

The desktop fixture used a normal checkout named MainDock and a linked ReviewDock with relative pointers in both directions. The linked checkout had its own branch and an untracked marker. The app used an isolated database.

1. From ReviewDock, confirm the selected row matches the active branch and MainDock has the **Primary** badge. The folder names are visible at the ends of both long paths. The first design cut off both names. See `artifacts/access-primary-reload.png`.
2. Open the primary context menu, confirm Lock and Remove are disabled, then press Escape. Focus returned to the primary row. Enter selected the existing tab without creating a third tab. A pointer click left the current tab unchanged. Space opened the other checkout. In CMG, use `press " "` for a literal space. The named Space key produced an empty key value in this run. See `artifacts/access-primary-menu.png` and `artifacts/access-primary-return.png`.
3. Close MainDock, filter for its folder name and open it again through the context menu at 125% CSS zoom. Only MainDock matched. The fixture parent folder also contained the word primary, so that search matched both paths. The isolated Chromium story verifies the badge search without this shared prefix. See `artifacts/access-primary-filter-zoom.png`.
4. Close ReviewDock and temporarily move its .git pointer aside. Opening the stale row showed an error, kept the main tab selected and registered no new tab. Restore the pointer and retry. The linked tab opened normally. See `artifacts/access-primary-disconnected.png` and `artifacts/access-primary-retry.png`.
5. Switch to the light theme, request reduced motion through page-side emulation and navigate from the keyboard. The label and folder names remained legible. Both indexes, branch tips, HEAD references, link directions and the untracked marker remained intact. Both tabs were removed from the isolated database. CMG page-error and error-console gates passed. See `artifacts/access-primary-light.png`.

Primary discovery checks the shared .git directory and local core settings. A separate Git directory or explicit worktree location may have no primary row. External processes can still replace a checkout between link validation and opening it.

## Limits

The Chromium story for **BulkIndexActions** verifies forward and backward tab order. In WebView2, CMG’s Shift+Tab produced a Tab keydown with `shiftKey=false` and `defaultPrevented=false`. It moved forward. Verify reverse navigation with a physical keyboard before signing off that behavior.

The status role and text were checked programmatically. Screen-reader speech, physical drive removal and system-level reduced motion still need separate checks. The [drive notification tests](repository-availability.md#drive-notification-tests) cover automatic retries when the selected tab cannot watch a disconnected drive.
