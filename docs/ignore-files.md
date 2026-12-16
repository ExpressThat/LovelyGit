# Ignore an untracked file

In **Working Changes**, right-click the untracked file. Choose the scope that fits the file.

| Action | Where the rule goes | Who sees it |
| --- | --- | --- |
| **Ignore exact path locally** | The repository’s `info/exclude` file in its common Git directory | You, across linked worktrees of this repository |
| **Add exact path to .gitignore** | The root `.gitignore` in this working tree | Teammates who get your change after you stage, commit and share it |

For example, selecting `docs/draft [2].txt` creates a rule for that exact path. It leaves `other/draft [2].txt` and `docs/draft 2.txt` alone. The file stays on disk. To undo the change, remove the added line from the corresponding ignore file and refresh **Working Changes**.

Ignore rules do not remove tracked files or erase earlier commits. Keep a separate backup of important local files. In particular, [sparse checkout](sparse-checkout.md) can remove ignored files in excluded directories.

## When the file stays visible

Git uses the last matching rule at the same level. A rule starting with `!` can make a path visible again. LovelyGit can append a new exact rule after an exception in the same file.

A closer `.gitignore` takes priority over one higher in the tree, and both take priority over `info/exclude`. If LovelyGit points to a conflicting rule, review the named file and line. For instance, `!*.tmp` in `docs/.gitignore` can keep `docs/notes.tmp` visible despite a rule in the root file. Check with your team before changing a shared exception.

## When an update is interrupted

If another operation is running, wait for it to finish. If the repository went offline, [reconnect the original checkout](../README.md#recover-a-missing-repository). Check the destination for the rule before retrying. An editor may have changed it or the write may already have finished.

LovelyGit prepares the change in a neighboring `.lock` file. It leaves an existing lock alone. If an interrupted operation left one behind, check which program owns it and preserve any edits before resolving the conflict. A failed status refresh can also leave the file list temporarily out of date.
