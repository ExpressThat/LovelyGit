# Resolve conflicts

Finish a paused merge, rebase, cherry-pick or revert. Work through one file at a time and review the final text before staging it.

## Read the conflict editor

Open **Working Changes** and select an unmerged file. The editor shows both sides and the output. Read the branch labels and surrounding text. During a rebase the incoming change can be your own commit being replayed.

![The conflict editor shows alternate versions above the editable output and the unresolved count.](/screens/conflict.png)

## Build the result

1. Select the next unresolved block. A chunk action takes a complete side of that block. Use line actions to combine individual parts.
2. Review the **Output** text. Edit it directly if neither side contains the complete result. **Omit conflict** leaves the disputed lines out, so check that adjacent text still makes sense.
3. **Reset** clears choices in the editor. Keep a separate copy of any handwritten resolution before resetting or closing.
4. Resolve the remaining blocks. Review the complete output and choose **Save & stage**. Check that the file leaves the unmerged group. Staging a resolution is separate from continuing the operation.

If another editor changed the file, preserve any work you need before reloading the latest comparison. Binary conflicts require choosing or preparing the correct file rather than editing text lines.

## Resolve a file with an external merge tool

Choose **Open external merge tool** in the conflict editor. LovelyGit runs your configured Git merge tool with a temporary copy of the selected file and index. Tools that need other project files or scripts in the working directory may need an absolute path. Use a trusted tool because it can still access the repository's Git directory.

Save and close the tool to let LovelyGit check the result and stage just that path. If you edited the file elsewhere, switched operations or disconnected the checkout, review the error before trying again. When LovelyGit cannot apply a completed merge, it shows the path to a temporary recovery copy. Copy it somewhere permanent before cleaning up temporary files, then compare it with the current file.

If a save was interrupted and a `.lovelygit-backup-…` file remains beside the original, inspect it and the staged changes before deleting it. It can contain your previous draft.

## Continue or abort a paused Git operation

Open **Working Changes** during a merge, cherry-pick, rebase or revert. Resolve and stage every conflict before choosing **Continue**. Git may pause again at another commit.

Choose **Abort** to review the operation before stopping it. **Keep resolving** receives focus. Press Escape to cancel. Aborting may discard edits you made while resolving conflicts. Once Git starts, wait for the result.

If the checkout goes offline, reconnect it and choose **Retry operation check**. If the operation changed, review the current one before proceeding. When another Git process is using the index, let it finish before retrying. After a timeout, check the repository before repeating the command.
