# Reset and reflog

Understand what moves when you reset a branch and how to look up a previous local branch position.

## Choose a reset mode

Right-click the target commit, choose **Reset** and check the destination branch and short ID. If unsure, cancel. Create a branch at the current tip to preserve committed history, and safely save uncommitted edits separately.

![Reset offers Soft, Mixed and Hard. The selected mode determines what happens to local changes.](/screens/reset.png)

- **Soft** moves the branch pointer and keeps the index and files as they were. Changes since the target can appear staged.
- **Mixed** also resets the index to the target. Edits left on disk can now appear unstaged.
- **Hard** also replaces tracked working files. It can permanently discard local edits and remove untracked paths that obstruct the checkout.

For a single recent local commit, [Undo last commit](/docs/commits) keeps changes staged. For a shared change, consider [Revert](/docs/pick-revert).

## Find an earlier branch position

![The reflog lists local branch movements with a filter for actions, names and hashes.](/screens/reflog.png)

Right-click a local branch and choose **View reflog**. Search by action, name or hash. Check the time and commit ID. Review the exact destination before using a reset action from an entry.

Reflogs are local and entries expire. They can help recover a previous commit, but they are not a backup of uncommitted files. If a commit is still visible in the graph, creating a branch there lets you inspect it without resetting your current work.
