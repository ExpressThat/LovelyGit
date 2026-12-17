# Compare revisions

Review the commits and files that differ between two branches or commits before deciding whether to integrate changes.

## Compare two branches

Right-click a local branch in **Refs**. Choose **Compare** with your current branch. Check the names at the top before interpreting direction.

![The branch comparison counts commits unique to each side and changed files.](/screens/compare.png)

The two commit counts describe work present on only one side. A zero on one side means that branch has no unique commits relative to the other. The file count describes the difference in content. Read the subjects and IDs, then inspect the file differences.

## Compare two commits

1. Right-click the earlier revision and select it as the comparison base.
2. Right-click the second revision and choose the comparison with that base.
3. Review additions and deletions in the direction shown. Swap your selection order if you meant to inspect the reverse change.

![The commit menu includes the comparison base action.](/screens/commit-menu.png)

## Decide what to do next

A comparison itself leaves the branches in place. **Merge** integrates the selected branch into the current one. **Rebase** replays your current work on a new base and can change commit IDs. Close the comparison if you only wanted to inspect the changes. See [merge and rebase](/docs/merge) before proceeding.
