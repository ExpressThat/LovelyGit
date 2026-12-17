# Remotes and upstreams

Connect your local repository to a hosting service or another Git repository and configure the upstream for each branch.

## Add a remote

![A repository with no remotes configured. Add remote starts the setup.](/screens/remotes.png)

Open **Manage remotes** from the toolbar or command palette. Choose **Add remote**, enter a short local name such as `origin` and enter the repository URL. Review the destination and save. Fetch to populate the remote branches.

A fetch URL is where incoming history comes from. A separate push URL lets the same remote publish somewhere else. Check both before sending private work. Use a credential helper or SSH agent for authentication.

## Choose a tracking branch

![The upstream dialog explains when no remote branches are available yet.](/screens/upstream.png)

Right-click a local branch and select **Manage upstream**. Select the intended remote branch and review the pairing before setting it. Setting an upstream changes tracking configuration. Push separately to publish commits. If the list is empty, check the remote and fetch.

Selecting a remote branch explicitly can create a local tracking branch. When a remote branch is removed, use fetch with prune to clear stale tracking information. Deleting a remote branch on the server is a separate action that affects collaborators.

## Recover an interrupted remote edit

If a remote disappears or its URL changes during verification, open **Manage remotes** and confirm the name, fetch URL and push URL before retrying. LovelyGit checks configured destinations so a missing remote such as `origin` cannot silently select an unrelated folder with the same name during that check. A local repository configured as the URL is still a valid destination.

**Fetch All** needs at least one remote included in the fetch. If all remotes are excluded, check the Git settings `remote.<name>.skipFetchAll` and `remote.<name>.skipDefaultUpdate`. For pushes, check any branch-specific `pushRemote` and repository-wide `remote.pushDefault` settings too.

While fetch, pull, push or a remote edit is running, LovelyGit keeps that checkout reserved. Wait for the operation to finish before closing its tab, reconnecting the folder, removing the worktree or committing there. You can switch to another repository while you wait.

If the checkout disappears or another checkout takes its place between steps, LovelyGit stops the edit. A rename or URL change may already have succeeded. Restore the original folder, reopen **Manage remotes** and check the name, fetch URL and push URL before retrying. If setting a separate push URL failed during an add, LovelyGit tries to remove only the new configuration section and leaves existing tracking refs in place.
