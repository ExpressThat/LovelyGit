# Branches

Use branches to develop work independently, switch between lines of history and manage local branch names and upstreams.

## Create a branch

![The current branch has a check mark. The menu also offers create, merge and rebase actions.](/screens/branches.png)

Open the branch selector and choose **Create new branch**. Give it a unique name such as `feature/star-labels`. The current commit is the starting point. To start from an earlier revision, right-click that commit and choose **Create branch**. Verify the active branch before committing.

## Switch branches and tags

Choose a local branch to switch to it. To create a local tracking branch, choose the remote branch explicitly. Selecting a tag checks out its commit with a detached HEAD.

If the selected branch or tag disappears, refresh the repository and choose again. LovelyGit keeps the current checkout in place even if another branch or tag has the same short name. While a commit or remote operation is running, wait before switching or editing branches in that checkout.

To inspect a release, right-click its tag in **Tags** or the graph and choose **Checkout … detached**. Review the commit subject and full ID. An annotated tag has its own object ID, so the dialog follows it to the commit you’ll actually open. Press Escape to cancel, or Tab from **Cancel** to **Checkout detached** and press Enter.

**Retry review** only reads the tag. If the tag moves before checkout, close the dialog and select the tag again to review its new commit. After a successful checkout, create a branch before committing work you want to keep.

Creating, signing, deleting or pushing a tag reserves that checkout until Git finishes. If LovelyGit says another operation is running, wait for it to finish and retry. You can keep working in other checkouts. If the folder goes missing, [reconnect the original repository](/docs/recovery) before retrying.

## Manage an existing branch

![Local branch actions for starlight while main is checked out.](/screens/branch-menu.png)

- **Compare** opens the [branch comparison](/docs/compare). **Switch** checks out that branch. A branch already active in another [worktree](/docs/worktrees) can be opened there.
- **Push to remote** publishes a branch. **Manage upstream** controls tracking. **View reflog** shows local movements of that reference.
- **Open branch on remote website** and **Create pull request** use the configured hosting site when supported. Confirm source and target branches on that site.
- **Merge** integrates the selected branch into the current one. **Rebase** moves the current branch’s changes onto the selected branch. Review [the direction](/docs/merge).
- **Rename branch** changes the local name. Verify tracking before publishing again. **Delete local branch** removes the local reference. Check for unmerged work and switch away first. A remote branch is separate.
