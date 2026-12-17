# Stash and restore

Pause unfinished work, switch tasks and restore the saved changes later without putting a temporary commit on your current branch.

## Save all or selected files

![The Stashes dialog lets you choose all changes or the current selection.](/screens/stash.png)

1. In **Working Changes**, tick specific files first if you want to stash a subset. Select **Stash**.
2. Enter a distinctive message. For example, `Night sky contrast and labels` tells you more than a branch name alone.
3. Choose **All changes** or **Selected files**. Check **Include untracked files** for new files Git does not track yet.
4. Choose **Stash changes**. Check the saved entry and which changes remain in the working tree before switching branches.

![A saved entry with Inspect, Branch, Apply, Pop and Delete actions.](/screens/stashed.png)

**Restore staged state** asks Git to reinstate the original index selection as well as the file contents. If another change overlaps, resolve the conflict and inspect the index before continuing.

## Review a saved stash

Open **Ctrl+K** and choose **Manage Stashes**, or select **Stash** in working changes. Use **Inspect** to read a diff without changing any files. **Apply** keeps the saved entry. **Pop** removes it on success. **Branch** restores the work on a new branch from its original base.

Stash numbers change when entries are added or removed. Check the message and commit ID before confirming **Delete stash**. LovelyGit checks the selected commit again before sending the command to Git. If the number now refers to different work, the action stops and the list refreshes. Select the intended stash again. Avoid editing the stash list from another client while Git is running.

**Pop** and **Branch** restore the reviewed commit before removing its stash entry. If you see **Work restored**, check your files and the branch name. Expand **Git details** to see why removal could not be confirmed. Use **Reload saved stashes** to get the current list.

If the entry remains, **Already applied** follows its commit ID even if Git renumbers it. Inspect it before deciding whether to delete it. Apply, Pop and Branch stay disabled for that commit until you close the dialog. Closing and reopening the dialog allows an intentional repeat restore.

When saving selected files, refresh the selection if a file became a folder. Choose the individual files you want to stash. If only new files changed, include untracked files and check the saved entry before leaving the checkout.

If the checkout goes offline, restore access and select **Reload saved stashes**. After a timeout, check the working tree and the stash list before repeating an action.
