# Commit graph

Read the branch lanes, identify a merge, open commit details and use the context menu without accidentally changing your checkout.

## Read the columns

![The coloured lines connect commits across several branches and merge points.](/screens/graph.png)

- **Branch** shows names pointing at a commit. A tag marks a named revision. Several labels can point at the same commit.
- **Graph** uses circles for commits and lines for ancestry. A merge has more than one parent. Follow the lines to see where the two histories meet. A lane colour helps follow a line and can be reused elsewhere.
- **Commit Message** shows the subject. **Hash** is an abbreviated object ID. **Author** shows who recorded the change and when. Widen a column when the text is clipped.

History loads in pages. The row directly below a merge may belong to another branch. Follow the parent link when you need the exact predecessor.

## Inspect a revision

![Commit Details for a palette change with one added file.](/screens/commit.png)

Select a row. Check the subject, author, date, changed files, additions, deletions and references. **Hash**, **Short** and **Subject** copy the corresponding value. Use the full ID for a precise handoff. Select a changed file for the diff or right-click it for [history and blame](/docs/file-history).

## Use the commit menu

![Right-click a commit message for actions on that revision.](/screens/commit-menu.png)

Opening details and copying a hash leave your checkout alone. Select a comparison base to [compare two commits](/docs/compare). Export a patch or archive to share changes or files. Create a branch or tag to name the revision.

**Checkout detached**, **Interactive rebase**, **Start bisect**, **Cherry-pick**, **Revert** and **Reset** can change your working state. Confirm the target commit and save local work first.

## Inspect without moving a branch

![Detached checkout confirms the exact revision you will open.](/screens/checkout.png)

Detached HEAD means Git points directly at a commit instead of a branch. You can inspect and run that version. If you make changes worth keeping, create a branch there before switching away. To return, select your original branch from the branch menu.
