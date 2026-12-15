# Review a tag before switching

Windows WebView2, 15 December 2026. Commit **Review and pin the commit before checking out a tag** follows `5c39e467`. This extends the [branch and tag name check](saved-branch-checkout.md).

## What changed

The sidebar can supply an annotation object ID while the commit graph supplies a commit ID. The first desktop trial reproduced a false moved-tag error from the sidebar. The review command now resolves the selected tag to its commit. The dialog shows the commit subject and full ID. It stays open on failure, so the user can read the error and cancel or retry.

The write checks the tag again. A change detected before the switch leaves the checkout alone. Git receives the reviewed commit ID, so a change after validation cannot redirect it. If the tag moves to a different commit, reopen the dialog to inspect the new target.

## Reproduction and evidence

Use a new disposable directory and isolated app data. Attach CMG to the compiled desktop. Put an annotated tag on the initial commit, add a second commit to the current branch and keep an untracked note in the working tree.

| Window | Check | Observed result |
| --- | --- | --- |
| 1440×1000 | Right-click the graph tag and review checkout | Cancel took focus. Tab advanced to Checkout detached. Escape restored focus to the tag pill. Reopening and confirming detached HEAD at the reviewed commit. |
| 1100×760 | Right-click the sidebar tag. Move the tag to the second commit while reviewing. | The full original ID stayed visible. The alert reported the move and focus returned to Cancel. HEAD remained on main, the index checksum matched and the untracked note was intact. Restoring the annotation and retrying succeeded. |
| 800×600 | Filter 50 tags for a long Unicode name under reduced-motion emulation. | The complete name wrapped without horizontal overflow. The commit subject, full ID and both buttons fit. Cancel restored focus to the sidebar row. |

The two entry points both showed commit `7aa450e` for annotation `bababfc`. CMG captured no page errors or error-level console messages. Reviewed screenshots and accessibility snapshots are local under `artifacts/tag-graph-review.*`, `tag-sidebar-review.*`, `tag-pinned.*` and `tag-small.*`.

## Coverage and limits

Storybook exercises the menu, dialog and lazy parent with keyboard navigation, cancellation, unavailable and delayed reads, a pending write, an error followed by retry, both themes, long labels and 125% zoom. Unit tests also cover old responses after tab changes, invalid IDs and read-only retries. Backend cases include nested packed tags, missing objects, non-commits and a tag update immediately before Git starts.

Screen-reader output and physical keyboard activation remain unverified. This review covers the checkout action. It leaves the rest of the branch and tag menu audit open.
