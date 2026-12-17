# Recover a repository

Reconnect a moved project, recover from a disconnected drive or remove a stale tab while keeping its files on disk.

## Identify the checkout

Confirm the path you intended to open. Check whether the drive is mounted and the folder is accessible. A linked worktree has a .git file pointing to shared metadata. Moving only that folder can break the link. Avoid creating a new repository inside the missing path.

## Recover a missing repository

If the open repository folder disappears, the tab shows **Repository unavailable**. When the folder returns to its saved path, LovelyGit rechecks it and reloads the graph, file changes and sync counts. If the drive disconnects and filesystem notifications stop, leave that tab selected. LovelyGit retries automatically, starting after two seconds and spacing checks up to 30 seconds apart. Select **Try again** for an immediate check.

The folder can return before Git finishes restoring `.git` and `HEAD`. Leave the tab selected while those files come back. LovelyGit watches for the missing metadata and checks again as soon as it starts listening, so you can resume editing once the checkout is available.

For a linked worktree, check that the main repository is also accessible. LovelyGit keeps the tab open if the worktree’s `.git` link, `commondir` file or `HEAD` is damaged. Once the metadata is repaired, the tab rechecks the worktree when Windows reports the change. If it stays offline, select **Try again**.

If the working tree moved, choose **Locate folder**. Use **Browse** or enter the full path to the folder containing `.git`. Check that it is the same project, then select **Reconnect**. LovelyGit checks Git metadata but cannot establish that the history matches an offline folder. The tab keeps its position and points to the new location. No files are moved. Press **Escape** to cancel.

If a different checkout takes the saved path, the tab stays unavailable even when both copies have the same commit. Use **Locate folder** for the original. To work with the replacement, choose **Remove entry** and open the replacement as a new repository. Removing an entry leaves the files on disk and clears any unsent drafts for that tab after confirmation.

LovelyGit records the directory identities in its own database. Existing tabs get this protection on the first successful check after upgrading. Restoring from backup or recreating Git metadata can change an identity. If the new location already has a tab, switch to that tab. **Open another repository** leaves the offline entry available.

## Open a different repository

Choose **Open another repository** to return to the new-tab screen while keeping the unavailable entry. Open a different project and come back after your drive reconnects.

![The new-tab screen offers Open Repo for choosing a separate working tree.](/screens/welcome.png)

## After a failed write

Review the graph, current branch, staged files and remote state. Commands can succeed before the connection drops. Refresh first. For a paused merge or rebase, follow [Continue or abort](/docs/conflicts#continue-or-abort-a-paused-git-operation). For a broken linked checkout, review [worktree registration](/docs/worktrees).
