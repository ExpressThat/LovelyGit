# Merge and rebase

Bring another branch’s changes into the one you are working on. The active branch is the destination, so check the direction before confirming.

## Compare before integrating

Save your work, fetch any remote updates and [compare the two branches](/docs/compare). If you want to merge `starlight` into `main`, switch to `main` first. Right-click `starlight` and review the full action name.

![The menu spells out the direction of merge and rebase.](/screens/branch-menu.png)

## Merge or replay

A **merge** keeps the existing commits. Git can move the branch forward if the destination is already an ancestor. Diverging branches can produce a merge commit with two parents.

![A merge review identifies the branch being brought into main.](/screens/merge.png)

A **rebase** takes commits unique to the active branch and replays them onto the selected base. To update your feature branch this way, first check out that feature branch and select main as the base. Replaying commits changes their IDs. Coordinate before rewriting shared history.

## Merge or rebase a local branch

Choose the local branch you want to merge or rebase onto. LovelyGit reads its exact local tip when you confirm and gives Git that commit ID. A tag or remote branch with the same name cannot take its place. If the branch disappeared, refresh the list and select again. Git may show the commit ID in the default merge message.

Merge, rebase, cherry-pick and revert reserve the selected checkout while Git runs. You can still work in another checkout. If the folder disappears after Git starts, reconnect the original folder and inspect its history and **Working Changes** before repeating the command. Git may already have applied changes.

## After confirming

Wait for Git. Inspect the graph for the resulting branch tip. If the operation pauses, open [Working Changes and resolve conflicts](/docs/conflicts). Rebasing can stop more than once as each commit is applied. Do not start a second integration while the first is paused.
