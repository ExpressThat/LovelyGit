# Ignore and discard

Keep local files out of the change list, share ignore rules or deliberately throw away unwanted edits.

## Choose the scope

![The new labels file is untracked and the palette file is already tracked.](/screens/changes.png)

Right-click an untracked file in **Working Changes**. **Ignore exact path locally** appends a rule to the common Git directory’s `info/exclude`. This affects your linked worktrees. **Add exact path to .gitignore** writes a rule in the root .gitignore. Stage, commit and push that file to share the rule.

For example, selecting `docs/draft [2].txt` creates a rule for that exact path. It leaves `other/draft [2].txt` and `docs/draft 2.txt` alone. The file stays on disk. To undo the change, remove the added line from the corresponding ignore file and refresh **Working Changes**.

Ignore rules do not remove tracked files or erase earlier commits. Keep a separate backup of important local files. In particular, [sparse checkout](/docs/sparse) can remove ignored files in excluded directories.

## When the file stays visible

Git uses the last matching rule at the same level. A rule starting with `!` can make a path visible again. LovelyGit can append a new exact rule after an exception in the same file.

A closer `.gitignore` takes priority over one higher in the tree, and both take priority over `info/exclude`. If LovelyGit points to a conflicting rule, review the named file and line. For instance, `!*.tmp` in `docs/.gitignore` can keep `docs/notes.tmp` visible despite a rule in the root file. Check with your team before changing a shared exception.

## When an update is interrupted

If another operation is running, wait for it to finish. If the repository went offline, [reconnect the original checkout](/docs/recovery). Check the destination for the rule before retrying. An editor may have changed it or the write may already have finished.

LovelyGit prepares the change in a neighboring `.lock` file. It leaves an existing lock alone. If an interrupted operation left one behind, check which program owns it and preserve any edits before resolving the conflict. A failed status refresh can also leave the file list temporarily out of date.

## Discard working changes

Select the files in **Working Changes** and choose **Discard**. Tracked files return to their staged versions. Untracked files are permanently deleted. Names like `report[1].txt` are treated literally. **Cancel** or Escape closes the review without changing files.

The confirmation button stays disabled while LovelyGit checks the files. It reads the selected contents and Git index again before starting Git. A changed review stops the operation. Refresh and review the new selection to continue. Large files can take longer to check.

Git restores tracked files first. LovelyGit checks the untracked files again before asking Git to remove them. If the second step fails, the tracked files may already have been restored. Check **Working Changes** before retrying.
