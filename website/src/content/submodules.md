# Submodules

A submodule is another repository inside your project. The parent commit records which revision belongs at that path.

## Read the list

![The submodule manager shows a nested repository’s path, source, state and available actions.](/screens/modules.png)

The recorded commit and the child’s current checkout can differ. Before updating, inspect any edits inside the nested repository. A clean parent working tree alone is insufficient evidence that the child has no valuable files.

## Find and manage submodules

Open **Manage submodules** in the toolbar. Filter by name, path or part of a commit ID. The list compares the checked-out commit with the one recorded in the parent’s HEAD. **Initialize** checks out an uninitialized module. **Sync URLs** updates local URL settings and **Update** brings the checkout to the commit recorded in the index.

If the parent disconnects or a completed operation cannot reload the list, restore access and choose **Refresh**. This reads the current state without repeating the Git operation.

## Choose the operation

**Initialize** prepares a registered child checkout. **Sync URLs** updates the local configuration from the project’s declarations. **Update** checks out the revision expected by the parent. It can require network access and separate credentials for the child.

If an update fails, check the URL and access to the recorded commit. Refresh and inspect the child’s current revision before retrying. When publishing a deliberate revision change, make the child commit available to collaborators before publishing the parent reference.

## Deinitialize a submodule safely

**Deinitialize** removes a submodule's checked-out files. Close its own LovelyGit tab and save local work first. The parent tab can stay open. Check the name, folder and commit before confirming. Escape cancels before removal starts. If the folder, branch, commit or submodule definition changes, refresh the list and review the target again.

LovelyGit checks the submodule directly, including ignored files such as local configuration and build outputs. Move any files you want to keep outside that folder. If the submodule is at another commit, preserve it on a branch before returning to the commit recorded in the parent's index. Check nested submodules separately before removing their parent.

Git may also refuse removal if you have local edits to `.gitmodules`. Review the changes and refresh the list before retrying. If files remain after Git runs, LovelyGit leaves them in place for inspection.
