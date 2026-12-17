# Stage and commit

Stage a whole file, a hunk or an individual line in LovelyGit. Review the Git index, make a commit and learn how to discard unwanted edits.

## Understand the file groups

The working tree contains the files on disk. The index, also called the staging area, holds the snapshot you are preparing.

![The Working Changes panel separates unstaged and staged files.](/screens/changes.png)

Open **Working Changes** on the right of the toolbar. Use the refresh button if another program has edited your files. Check the active tab and branch. **Added** identifies new content, **Modified** an edit and **Deleted** a removal. Conflicts need [resolution](/docs/conflicts) before a merge can continue.

Select a row to read its diff. Checkboxes select files for a group action. The stage button on an individual row adds that file to the index. **Stage all** includes all eligible changes in its scope. **Unstage all** removes changes from the index and keeps the edits on disk.

## Stage or unstage individual files

To leave an untracked file out of future commits, right-click it in **Working Changes**. Choose whether to [ignore the exact path locally or share a rule with your team](/docs/ignore).

In **Working Changes**, select the files you want to stage or unstage. If a file has become a directory, refresh the list and choose its individual files. LovelyGit checks the whole selection before sending it to Git, even when a directory exists only in the index or the current commit. An initialized, tracked submodule can still be staged as a single entry.

If another process changed the index or HEAD during the check, review the refreshed list before retrying. If the checkout disappeared while Git was running, reconnect the original checkout and inspect **Working Changes** first. Git may already have applied the selection.

![The plus controls beside the new lines stage selected changes.](/screens/diff.png)

## Stage part of a file

Open a file in **Working Changes** and choose a changed line or hunk. You can stage a later insertion while leaving earlier edits unstaged. In the combined view, the replacement button moves the old and new lines together.

After each selection, the diff reloads from the index. A partly staged file contributes two changes, one in each group. You can keep staging the remaining lines without reopening the file. Focus returns to the diff, or to **Back to working changes** when the comparison is empty. If Git succeeded but the refresh failed, **Retry** reloads the comparison without repeating the write.

LovelyGit checks the selected text, positions and line endings against a fresh comparison. If the selection no longer matches, use **Retry** to reload the diff, then select the lines again. An invalid line stops the entire hunk. Include the adjacent final newline change if the two lines would otherwise run together. Use whole-file staging for binary files, non-UTF-8 text and symbolic links.

While a commit or remote operation is running, wait for it to finish before staging, unstaging, discarding files, resetting the branch or undoing the last commit in the same checkout. You can keep working in another repository.

When discarding a mix of tracked and untracked files, LovelyGit restores the tracked files first. If the folder disappears or a different checkout takes its place, LovelyGit stops before the next Git command. Reconnect the original folder and review the remaining changes before retrying.

![Only the background change has been staged. Other edits to the same file remain unstaged.](/screens/stage.png)

## Create the commit

1. Review each item under **Staged files**. Check for accidental keys, credentials and unrelated files.
2. Expand **Commit staged changes**. Enter a short title describing the change and an optional body explaining why.
3. Confirm the author and whether **Sign this commit** is appropriate. Leave **Amend last commit** off to create a new revision.
4. Choose **Commit** and verify the graph and remaining changes. [Push](/docs/sync) when you are ready to share it.

## Discard working changes

Select the files in **Working Changes** and choose **Discard**. Tracked files return to their staged versions. Untracked files are permanently deleted. Names like `report[1].txt` are treated literally. **Cancel** or Escape closes the review without changing files.

The confirmation button stays disabled while LovelyGit checks the files. It reads the selected contents and Git index again before starting Git. A changed review stops the operation. Refresh and review the new selection to continue. Large files can take longer to check.

Git restores tracked files first. LovelyGit checks the untracked files again before asking Git to remove them. If the second step fails, the tracked files may already have been restored. Check **Working Changes** before retrying.
