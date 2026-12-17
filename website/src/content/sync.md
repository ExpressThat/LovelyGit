# Fetch, pull and push

Update remote-tracking branches, bring changes into your working branch and publish local commits. Check the active branch and remote before every transfer.

## Choose what the down arrow does

![The fetch and pull menu changes which action the main button runs.](/screens/fetch.png)

Open the chevron next to the down arrow. Choosing a default changes what a subsequent click on the main button runs.

- **Fetch All** downloads objects and updates remote-tracking information without integrating commits into your current branch.
- **Fetch All & Prune** also removes stale remote-tracking references. Check that the remote is correct first.
- **Pull** fetches and integrates using Git’s configured behaviour.
- **Pull (fast-forward only)** advances the branch only when no divergent local commits need integration. If refused, compare the histories first.
- **Pull (rebase)** fetches and replays local commits on the incoming history. Save local edits and check whether your commits have already been shared.

## Publish commits

Check the current branch, its [upstream](/docs/remotes) and the intended destination. The incoming and outgoing counts summarize known differences. Fetch to refresh them. Select **Push** to send commits. Unsaved files and uncommitted changes stay local.

![More push actions exposes Force push with lease separately from a normal push.](/screens/push.png)

## Respond to a rejected push

If another person pushed first, fetch, compare and agree on the correct integration. Retry a normal push after integrating their work. Check write permissions and branch protection if the server still refuses.

**Force push with lease** can replace remote history. The lease checks that the remote tip matches the expected revision. It can still remove shared commits you already knew about. Use it only after coordinating a deliberate history rewrite. Stop and review the new commits if the lease fails.
