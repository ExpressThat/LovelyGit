# Drafts, amend and undo

Correct a local commit message, add a missed change or undo the last commit while keeping the work staged.

## Choose the right action

- **Commit** creates a new snapshot of the index. Your unstaged edits stay in the working tree.
- **Amend last commit** replaces the tip with a new commit. Review all staged changes, even if you only meant to edit the title.
- **Undo last commit** moves the branch back one commit and keeps the work staged.
- **Revert** creates a new commit that reverses an earlier one. Prefer [revert](/docs/pick-revert) when the commit is already shared.

![The composer shows the message, identity, signing and amend controls.](/screens/stage.png)

## Resume a commit draft

Open **Working Changes** and expand **Commit staged changes**. Your title and body stay in memory for that repository when you collapse the composer, close the panel, switch tabs, or temporarily lose the folder. Look for **Draft** when you return. A failed commit keeps the text for retry. A successful commit clears the submitted draft, even if refreshing the graph fails.

Enable **Amend last commit** to review the branch and short commit ID. Switching it off restores your regular draft. Reopening the panel starts in normal mode. Enable Amend again to resume the draft for that branch and commit. Two branches pointing to the same commit keep separate amend drafts. If you switch branches elsewhere, turn Amend off and on again to review the new target. An amend reviewed on a detached HEAD leaves local branches untouched.

Choose **Undo last commit** to review the branch, commit and message. **Cancel** receives focus first. Press Escape to cancel or Tab to **Undo commit** and press Enter to confirm. Undo moves the reviewed branch to its first parent and keeps the changes staged. It is unavailable on a detached HEAD or an initial commit. If the branch or commit changed, close the dialog and reopen it to review again.

If a commit times out, Git may still be running a hook or waiting for a signature. Check the commit history before retrying.

After Git commits, LovelyGit schedules automatic maintenance in the background. If the folder goes offline, a different checkout takes its place or you remove the saved tab, LovelyGit skips the outdated maintenance request. A maintenance failure does not undo a successful commit. Reconnect the original checkout to review its history.

![Undo last commit shows the branch and commit before moving the branch.](/screens/undo.png)

## Check the result

After an amend, expect a different hash and a revised message or file list. After undo, check the previous commit is at the tip and your changes are staged. If the old commit is needed again, consult the [reflog](/docs/reset) before making more changes.
