# Cherry-pick and revert

Bring a specific change onto another branch or record a new commit that reverses an earlier change.

## Copy a change

Check out the destination branch. Find the source commit in the graph, right-click it and select **Cherry-pick**. Read the destination and subject in the review.

![Cherry-pick applies the selected change to the checked-out branch.](/screens/pick.png)

This creates a new commit on the destination. The original commit stays on its own branch. A fix that depended on an earlier change may need that prerequisite too.

## Reverse a change

To undo an already shared change, check out the branch that needs the correction. Right-click the original commit and choose **Revert**. Confirm the subject and destination.

![Revert records a new change on main, preserving the original history.](/screens/revert.png)

The original commit remains visible. Reverting differs from [reset](/docs/reset), which moves a branch. A merge commit has multiple parents, so check the available action and avoid guessing at the intended parent.

## Work with a selection

Use Ctrl or ⌘ while selecting individual rows, or Shift to extend a range. Check the count and order in the confirmation. Pick dependencies before the commits that use them. When undoing dependent changes, review the reverse order.

If Git pauses, check which changes already landed. Resolve the remaining files and choose **Continue** or review **Abort**. After a timeout, inspect the graph before repeating the operation.
