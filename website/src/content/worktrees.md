# Linked worktrees

Keep more than one branch checked out in separate folders that share a repository’s history. Use this for a hotfix while another branch has unfinished changes.

## Choose a branch and location

![A destination folder for an additional checkout of the starlight branch.](/screens/worktree.png)

Each worktree has its own working files, index and HEAD. Branch and tag references are shared. Use an empty sibling directory. Keep it separate from the original project folder to avoid accidentally tracking the checkout itself.

## Create a linked worktree

In **Refs → Worktrees**, select **Create worktree** and choose a local branch. If it already has a checkout, open that folder. Otherwise, use **Browse** to choose an empty folder or enter the absolute path of a new one. Keep it outside Git metadata folders. A saved repository still owns its path while its drive is disconnected.

If the source checkout, destination or branch changes during setup, check the folders and refresh the branch list before trying again. If Git created the checkout but LovelyGit could not verify its link or branch, inspect the new folder first. LovelyGit leaves its files in place.

If creation or locking fails, the dialog keeps your path or lock reason. Correct it and press **Enter** to retry, or **Escape** to cancel. After a timeout, check the folder and worktree list first. Git may still be working.

Switching tabs leaves a running Git command alone. A late response can update the saved tabs, but it won't pull you back to another repository or replace a new dialog.

## Switch between worktrees

In **Refs → Worktrees**, the highlighted row is the active checkout. **Primary** marks the original checkout even if its branch has a different name or HEAD is detached. Filter for `primary` to find it from a linked checkout. Double-click a row or focus it and press Enter or Space. Opening a saved worktree returns to its tab. Your branch and local edits stay in place.

Right-click a row to open, reveal or launch a terminal in that checkout. Lock, Unlock and Remove are unavailable for the current and primary rows. If a linked checkout has moved or another repository has taken its place, LovelyGit checks both Git pointers before opening it.

If one row disappears, check the worktree registration and its HEAD. LovelyGit hides ambiguous paths, damaged backlinks and unreadable sibling HEADs so you can keep using the other checkouts. You can still lock or unlock a registered portable checkout while its drive is offline. **Lock reason unavailable** means the lock still applies.

Restore the correct folder or repair the link with Git. When the filesystem reports a change to the worktree registration, LovelyGit updates the list automatically. If the change is missed, reopen the repository to refresh it.

LovelyGit infers the primary path from an ordinary shared `.git` directory. It avoids guessing the parent of a bare repository or a separate Git directory.

## Remove a linked worktree

From a different checkout, right-click the worktree in the sidebar and choose **Remove worktree…**. Check the path and branch. If HEAD is detached, create a branch first to keep its commits reachable. Git deletes the linked folder and its worktree metadata. LovelyGit closes the corresponding saved tab after Git succeeds.

Choose **Keep worktree** or press Escape to cancel before removal starts. An unsent commit or amend draft requires separate discard approval. **Force removal if files have changes** can permanently delete local files. Force does not override a pending commit, a locked checkout or a different saved tab.

If the tab or HEAD changed, refresh and review the worktree again. After a timeout, check the folder and refresh the list before retrying. Git may still be working.
