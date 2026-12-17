# Interactive rebase

Reorder, combine, rename or remove local commits before sharing a branch. Interactive rebase rewrites the selected part of its history.

## Choose the base

Start on the branch to edit and commit or stash other changes. Create a backup branch at the current tip if you may need it. Right-click the commit immediately before the first one you want to edit and choose the interactive rebase action. The selected base stays in place.

![The rebase plan shows three commits in replay order and a separate action for each.](/screens/plan.png)

## Edit the plan

Read from oldest to newest. Move rows with the handles or move buttons. Check that an earlier change does not depend on a later one.

- **Pick** keeps a commit in the sequence.
- **Reword** keeps its changes and lets you replace the message.
- **Squash** folds it into the preceding kept commit and combines messages.
- **Fixup** folds its changes into the preceding commit without retaining its message.
- **Drop** leaves that commit and its changes out of the new history.

A squash or fixup needs an earlier commit. Keep at least one commit. If the range contains a merge that LovelyGit cannot replay, choose a shorter linear range or stop and review another approach.

## Apply and verify

Check the base, active branch and count before confirming **Rebase**. Use [conflict resolution](/docs/conflicts) if Git stops. Compare the new tip against your backup branch and run your project’s tests. A push after a rewrite may require special handling. Review the [lease warning](/docs/sync#respond-to-a-rejected-push) before publishing.
