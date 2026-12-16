# LovelyGit

LovelyGit is a desktop Git client for Windows, macOS and Linux. Start with the commit graph, inspect a change in context, and stage the lines you want to ship.

[Release signing and secrets](docs/releasing/README.md) · [Storybook and accessibility tests](LovelyGit/Frontend/stories/README.md) · [Performance measurements](docs/performance/workflow-coverage.md) · [Accessibility audit](VISUAL_ACCESSIBILITY_AUDIT.md)

## Working with a repository

- Open an existing working tree, clone a remote, or initialize a new repository. Switch between projects with the tab bar.
- Search history with **Ctrl+F** or open the command palette with **Ctrl+K**. Inspect merge parents, file history, blame and side-by-side diffs.
- Stage files, hunks or individual lines. [Check your commit identity](docs/commit-identity.md), commit, amend, stash, compare branches and resolve conflicts in the same workspace.
- Manage worktrees, interactive rebases, remotes, tags, submodules, [sparse checkout](docs/sparse-checkout.md) and Git LFS.

### Switch repositories from the keyboard

Open the command palette with **Ctrl+K** or **⌘K**. Type `@` or select **Repositories** to hide actions. Type a name or part of a path, then use **↑** and **↓** to choose a tab. **Enter** switches to it and **Escape** keeps your current tab.

For example, `@harbor` puts **Harbor** ahead of **Harbor Docs**. If two projects share a name, try `@team/harbor` or `@harbor team`. Either slash style works. To search for a name that starts with `@`, type it twice.

### Switch branches and tags

Choose a local branch to switch to it. To create a local tracking branch, choose the remote branch explicitly. Selecting a tag checks out its commit with a detached HEAD.

If the selected branch or tag disappears, refresh the repository and choose again. LovelyGit keeps the current checkout in place even if another branch or tag has the same short name. While a commit or remote operation is running, wait before switching or editing branches in that checkout.

To inspect a release, right-click its tag in **Tags** or the graph and choose **Checkout … detached**. Review the commit subject and full ID. An annotated tag has its own object ID, so the dialog follows it to the commit you’ll actually open. Press Escape to cancel, or Tab from **Cancel** to **Checkout detached** and press Enter.

**Retry review** only reads the tag. If the tag moves before checkout, close the dialog and select the tag again to review its new commit. After a successful checkout, create a branch before committing work you want to keep.

Creating, signing, deleting or pushing a tag reserves that checkout until Git finishes. If LovelyGit says another operation is running, wait for it to finish and retry. You can keep working in other checkouts. If the folder goes missing, [reconnect the original repository](#recover-a-missing-repository) before retrying.

### Stage or unstage individual files

To leave an untracked file out of future commits, right-click it in **Working Changes**. Choose whether to [ignore the exact path locally or share a rule with your team](docs/ignore-files.md).

In **Working Changes**, select the files you want to stage or unstage. If a file has become a directory, refresh the list and choose its individual files. LovelyGit checks the whole selection before sending it to Git, even when a directory exists only in the index or the current commit. An initialized, tracked submodule can still be staged as a single entry.

If another process changed the index or HEAD during the check, review the refreshed list before retrying. If the checkout disappeared while Git was running, reconnect the original checkout and inspect **Working Changes** first. Git may already have applied the selection.

### Apply a patch

Choose **Apply patch** on the toolbar and select a unified diff or patch up to 20 MiB. Check the file list and line counts. **Reverse patch** shows the inverse additions and deletions. **Stage applied changes** updates both the index and the working tree. Leave it off to edit the working tree alone.

The preview summarizes text changes. Read the original patch before applying unfamiliar changes, especially binary changes or file operations. Large previews list up to 5,000 files. Press Tab to reach the scrolling list and use the arrow keys or Page Down to review it.

Switching tabs clears the review. If the file, checkout, branch or commit changes, cancel the preview and choose the patch again. If a command times out or the drive disconnects during application, inspect the files and index before retrying.

### Stage part of a file

Open a file in **Working Changes** and choose a changed line or hunk. You can stage a later insertion while leaving earlier edits unstaged. In the combined view, the replacement button moves the old and new lines together.

After each selection, the diff reloads from the index. A partly staged file contributes two changes, one in each group. You can keep staging the remaining lines without reopening the file. Focus returns to the diff, or to **Back to working changes** when the comparison is empty. If Git succeeded but the refresh failed, **Retry** reloads the comparison without repeating the write.

LovelyGit checks the selected text, positions and line endings against a fresh comparison. If the selection no longer matches, use **Retry** to reload the diff, then select the lines again. An invalid line stops the entire hunk. Include the adjacent final newline change if the two lines would otherwise run together. Use whole-file staging for binary files, non-UTF-8 text and symbolic links.

While a commit or remote operation is running, wait for it to finish before staging, unstaging, discarding files, resetting the branch or undoing the last commit in the same checkout. You can keep working in another repository.

When discarding a mix of tracked and untracked files, LovelyGit restores the tracked files first. If the folder disappears or a different checkout takes its place, LovelyGit stops before the next Git command. Reconnect the original folder and review the remaining changes before retrying.

### Resume a commit draft

Open **Working Changes** and expand **Commit staged changes**. Your title and body stay in memory for that repository when you collapse the composer, close the panel, switch tabs, or temporarily lose the folder. Look for **Draft** when you return. A failed commit keeps the text for retry. A successful commit clears the submitted draft, even if refreshing the graph fails.

Enable **Amend last commit** to review the branch and short commit ID. Switching it off restores your regular draft. Reopening the panel starts in normal mode. Enable Amend again to resume the draft for that branch and commit. Two branches pointing to the same commit keep separate amend drafts. If you switch branches elsewhere, turn Amend off and on again to review the new target. An amend reviewed on a detached HEAD leaves local branches untouched.

Choose **Undo last commit** to review the branch, commit and message. **Cancel** receives focus first. Press Escape to cancel or Tab to **Undo commit** and press Enter to confirm. Undo moves the reviewed branch to its first parent and keeps the changes staged. It is unavailable on a detached HEAD or an initial commit. If the branch or commit changed, close the dialog and reopen it to review again.

If a commit times out, Git may still be running a hook or waiting for a signature. Check the commit history before retrying.

After Git commits, LovelyGit schedules automatic maintenance in the background. If the folder goes offline, a different checkout takes its place or you remove the saved tab, LovelyGit skips the outdated maintenance request. A maintenance failure does not undo a successful commit. Reconnect the original checkout to review its history.

### Close a repository safely

Tab from a repository name to its close button. For a tab without a draft, confirm **Sure?** or press Escape to cancel. Closing a tab removes it from recent repositories. Files on disk stay in place.

If you have an unsent message, **Keep repository** preserves it. **Discard draft and remove** clears both regular and amended messages for that repository after removal succeeds. The same warning appears when removing a recent repository or an unavailable folder. While a commit is pending, wait for it to finish before closing the tab.

Drafts live in memory. Copy any text you need before quitting LovelyGit.

### Recover an interrupted remote edit

If a remote disappears or its URL changes during verification, open **Manage remotes** and confirm the name, fetch URL and push URL before retrying. LovelyGit checks configured destinations so a missing remote such as `origin` cannot silently select an unrelated folder with the same name during that check. A local repository configured as the URL is still a valid destination.

**Fetch All** needs at least one remote included in the fetch. If all remotes are excluded, check the Git settings `remote.<name>.skipFetchAll` and `remote.<name>.skipDefaultUpdate`. For pushes, check any branch-specific `pushRemote` and repository-wide `remote.pushDefault` settings too.

While fetch, pull, push or a remote edit is running, LovelyGit keeps that checkout reserved. Wait for the operation to finish before closing its tab, reconnecting the folder, removing the worktree or committing there. You can switch to another repository while you wait.

If the checkout disappears or another checkout takes its place between steps, LovelyGit stops the edit. A rename or URL change may already have succeeded. Restore the original folder, reopen **Manage remotes** and check the name, fetch URL and push URL before retrying. If setting a separate push URL failed during an add, LovelyGit tries to remove only the new configuration section and leaves existing tracking refs in place.

### Create a linked worktree

In **Refs → Worktrees**, select **Create worktree** and choose a local branch. If it already has a checkout, open that folder. Otherwise, use **Browse** to choose an empty folder or enter the absolute path of a new one. Keep it outside Git metadata folders. A saved repository still owns its path while its drive is disconnected.

If the source checkout, destination or branch changes during setup, check the folders and refresh the branch list before trying again. If Git created the checkout but LovelyGit could not verify its link or branch, inspect the new folder first. LovelyGit leaves its files in place.

If creation or locking fails, the dialog keeps your path or lock reason. Correct it and press **Enter** to retry, or **Escape** to cancel. After a timeout, check the folder and worktree list first. Git may still be working.

Switching tabs leaves a running Git command alone. A late response can update the saved tabs, but it won't pull you back to another repository or replace a new dialog.

### Switch between worktrees

In **Refs → Worktrees**, the highlighted row is the active checkout. **Primary** marks the original checkout even if its branch has a different name or HEAD is detached. Filter for `primary` to find it from a linked checkout. Double-click a row or focus it and press Enter or Space. Opening a saved worktree returns to its tab. Your branch and local edits stay in place.

Right-click a row to open, reveal or launch a terminal in that checkout. Lock, Unlock and Remove are unavailable for the current and primary rows. If a linked checkout has moved or another repository has taken its place, LovelyGit checks both Git pointers before opening it.

If one row disappears, check the worktree registration and its HEAD. LovelyGit hides ambiguous paths, damaged backlinks and unreadable sibling HEADs so you can keep using the other checkouts. You can still lock or unlock a registered portable checkout while its drive is offline. **Lock reason unavailable** means the lock still applies.

Restore the correct folder or repair the link with Git. When the filesystem reports a change to the worktree registration, LovelyGit updates the list automatically. If the change is missed, reopen the repository to refresh it.

LovelyGit infers the primary path from an ordinary shared `.git` directory. It avoids guessing the parent of a bare repository or a separate Git directory.

### Remove a linked worktree

From a different checkout, right-click the worktree in the sidebar and choose **Remove worktree…**. Check the path and branch. If HEAD is detached, create a branch first to keep its commits reachable. Git deletes the linked folder and its worktree metadata. LovelyGit closes the corresponding saved tab after Git succeeds.

Choose **Keep worktree** or press Escape to cancel before removal starts. An unsent commit or amend draft requires separate discard approval. **Force removal if files have changes** can permanently delete local files. Force does not override a pending commit, a locked checkout or a different saved tab.

If the tab or HEAD changed, refresh and review the worktree again. After a timeout, check the folder and refresh the list before retrying. Git may still be working.

### Read notifications while committing

While **Working Changes** is visible, notifications appear below the panel title. Hover over the messages or focus a **Dismiss notification** button to pause the timer. Tab through the stack and use Enter or Escape on the focused button to dismiss one message. Error messages use an alert, and progress and success messages use a status announcement.

### Merge or rebase a local branch

Choose the local branch you want to merge or rebase onto. LovelyGit reads its exact local tip when you confirm and gives Git that commit ID. A tag or remote branch with the same name cannot take its place. If the branch disappeared, refresh the list and select again. Git may show the commit ID in the default merge message.

Merge, rebase, cherry-pick and revert reserve the selected checkout while Git runs. You can still work in another checkout. If the folder disappears after Git starts, reconnect the original folder and inspect its history and **Working Changes** before repeating the command. Git may already have applied changes.

### Resolve a file with an external merge tool

Choose **Open external merge tool** in the conflict editor. LovelyGit runs your configured Git merge tool with a temporary copy of the selected file and index. Tools that need other project files or scripts in the working directory may need an absolute path. Use a trusted tool because it can still access the repository's Git directory.

Save and close the tool to let LovelyGit check the result and stage just that path. If you edited the file elsewhere, switched operations or disconnected the checkout, review the error before trying again. When LovelyGit cannot apply a completed merge, it shows the path to a temporary recovery copy. Copy it somewhere permanent before cleaning up temporary files, then compare it with the current file.

If a save was interrupted and a `.lovelygit-backup-…` file remains beside the original, inspect it and the staged changes before deleting it. It can contain your previous draft.

### Manage Git LFS

Use **Git LFS** to initialize local hooks, track a pattern such as `*.psd`, or manage the local object cache. **Filter tracked patterns** searches the first 10,000 distinct patterns in the root `.gitattributes`. LovelyGit checks edits beyond that limit too. **Refresh** reads the latest state without repeating a command.

If the folder disappears during a command, reconnect the original checkout and review its files before retrying. Git LFS may have finished. The checkout stays reserved while Git runs, so other tabs remain usable. Before pruning, press **Escape** to cancel or confirm to remove unused local objects. Switching tabs dismisses a pending confirmation.

### Find and manage submodules

Open **Manage submodules** in the toolbar. Filter by name, path or part of a commit ID. The list compares the checked-out commit with the one recorded in the parent’s HEAD. **Initialize** checks out an uninitialized module. **Sync URLs** updates local URL settings and **Update** brings the checkout to the commit recorded in the index.

If the parent disconnects or a completed operation cannot reload the list, restore access and choose **Refresh**. This reads the current state without repeating the Git operation.

### Deinitialize a submodule safely

**Deinitialize** removes a submodule's checked-out files. Close its own LovelyGit tab and save local work first. The parent tab can stay open. Check the name, folder and commit before confirming. Escape cancels before removal starts. If the folder, branch, commit or submodule definition changes, refresh the list and review the target again.

LovelyGit checks the submodule directly, including ignored files such as local configuration and build outputs. Move any files you want to keep outside that folder. If the submodule is at another commit, preserve it on a branch before returning to the commit recorded in the parent's index. Check nested submodules separately before removing their parent.

Git may also refuse removal if you have local edits to `.gitmodules`. Review the changes and refresh the list before retrying. If files remain after Git runs, LovelyGit leaves them in place for inspection.

### Find a regression with bisect

Start on a revision where you can reproduce the bug. Right-click an earlier working commit in the graph and choose **Start bisect**. Git uses that commit as good and the current HEAD as bad. Save local edits before starting because Git may switch revisions.

Test the revision shown in the bisect panel. Choose **Good** if it works, **Bad** if it reproduces the bug or **Skip** if you cannot test it. When Git identifies the first bad commit, **Reset** ends the session and returns you to the starting checkout.

If a merge, rebase, cherry-pick or revert is paused, finish or abort it before changing bisect. If another tool changes the session or your drive disconnects, reconnect the original checkout, reload the session and check which revision is selected. If Git already ran, inspect the result before repeating the action.

### Continue or abort a paused Git operation

Open **Working Changes** during a merge, cherry-pick, rebase or revert. Resolve and stage every conflict before choosing **Continue**. Git may pause again at another commit.

Choose **Abort** to review the operation before stopping it. **Keep resolving** receives focus. Press Escape to cancel. Aborting may discard edits you made while resolving conflicts. Once Git starts, wait for the result.

If the checkout goes offline, reconnect it and choose **Retry operation check**. If the operation changed, review the current one before proceeding. When another Git process is using the index, let it finish before retrying. After a timeout, check the repository before repeating the command.

### Discard working changes

Select the files in **Working Changes** and choose **Discard**. Tracked files return to their staged versions. Untracked files are permanently deleted. Names like `report[1].txt` are treated literally. **Cancel** or Escape closes the review without changing files.

The confirmation button stays disabled while LovelyGit checks the files. It reads the selected contents and Git index again before starting Git. A changed review stops the operation. Refresh and review the new selection to continue. Large files can take longer to check.

Git restores tracked files first. LovelyGit checks the untracked files again before asking Git to remove them. If the second step fails, the tracked files may already have been restored. Check **Working Changes** before retrying.

### Review a saved stash

Open **Ctrl+K** and choose **Manage Stashes**, or select **Stash** in working changes. Use **Inspect** to read a diff without changing any files. **Apply** keeps the saved entry. **Pop** removes it on success. **Branch** restores the work on a new branch from its original base.

Stash numbers change when entries are added or removed. Check the message and commit ID before confirming **Delete stash**. LovelyGit checks the selected commit again before sending the command to Git. If the number now refers to different work, the action stops and the list refreshes. Select the intended stash again. Avoid editing the stash list from another client while Git is running.

**Pop** and **Branch** restore the reviewed commit before removing its stash entry. If you see **Work restored**, check your files and the branch name. Expand **Git details** to see why removal could not be confirmed. Use **Reload saved stashes** to get the current list.

If the entry remains, **Already applied** follows its commit ID even if Git renumbers it. Inspect it before deciding whether to delete it. Apply, Pop and Branch stay disabled for that commit until you close the dialog. Closing and reopening the dialog allows an intentional repeat restore.

When saving selected files, refresh the selection if a file became a folder. Choose the individual files you want to stash. If only new files changed, include untracked files and check the saved entry before leaving the checkout.

If the checkout goes offline, restore access and select **Reload saved stashes**. After a timeout, check the working tree and the stash list before repeating an action.

### Recover a missing repository

If the open repository folder disappears, the tab shows **Repository unavailable**. When the folder returns to its saved path, LovelyGit rechecks it and reloads the graph, file changes and sync counts. If the drive disconnects and filesystem notifications stop, leave that tab selected. LovelyGit retries automatically, starting after two seconds and spacing checks up to 30 seconds apart. Select **Try again** for an immediate check.

The folder can return before Git finishes restoring `.git` and `HEAD`. Leave the tab selected while those files come back. LovelyGit watches for the missing metadata and checks again as soon as it starts listening, so you can resume editing once the checkout is available.

For a linked worktree, check that the main repository is also accessible. LovelyGit keeps the tab open if the worktree’s `.git` link, `commondir` file or `HEAD` is damaged. Once the metadata is repaired, the tab rechecks the worktree when Windows reports the change. If it stays offline, select **Try again**.

If the working tree moved, choose **Locate folder**. Use **Browse** or enter the full path to the folder containing `.git`. Check that it is the same project, then select **Reconnect**. LovelyGit checks Git metadata but cannot establish that the history matches an offline folder. The tab keeps its position and points to the new location. No files are moved. Press **Escape** to cancel.

If a different checkout takes the saved path, the tab stays unavailable even when both copies have the same commit. Use **Locate folder** for the original. To work with the replacement, choose **Remove entry** and open the replacement as a new repository. Removing an entry leaves the files on disk and clears any unsent drafts for that tab after confirmation.

LovelyGit records the directory identities in its own database. Existing tabs get this protection on the first successful check after upgrading. Restoring from backup or recreating Git metadata can change an identity. If the new location already has a tab, switch to that tab. **Open another repository** leaves the offline entry available.

## Build locally

Use the .NET 10 SDK, Node.js 24, pnpm 11.3.0 and Git. CI also installs the .NET 8 SDK. Run these commands from the repository root in PowerShell.

```powershell
Set-Location LovelyGit
dotnet tool restore
Set-Location Frontend
pnpm install --frozen-lockfile
pnpm prod
Set-Location ..
dotnet run --launch-profile http
```

The production frontend build generates TypeScript contracts and writes the web assets to `LovelyGit/wwwroot`. The desktop host loads those assets in an InfiniFrame window. The debug profile enables WebView2 diagnostics on port 9333. For the same Git binaries used in distribution, see [Bundled Git](LovelyGit/BundledTools/Git/README.md).

## Architecture and tests

React and TypeScript communicate with the .NET backend through [typed native messages](LovelyGit/Services/NativeMessaging/NativeMessageType.cs). A [native Git parser](LovelyGit/Services/Git/LovelyFastGitParser) reads objects and refs for history browsing. Git handles operations such as committing, merging and synchronizing with remotes. BLite stores local settings, known repositories and disposable cache data.

Run `pnpm test` from `LovelyGit/Frontend`. On Windows, run the following from the repository root for backend verification.

```powershell
./scripts/Test-LovelyGitSessionHealth.ps1
./scripts/Invoke-LovelyGitTestGate.ps1
./scripts/Test-FileLength.ps1
```

See [AGENTS.md](AGENTS.md) for the disposable-repository rules and real desktop test workflow.

## Component documentation

From `LovelyGit/Frontend`, run `pnpm storybook` and open the [component workshop](http://localhost:6006). **Reference → Component index** lists exported components, props, and callers. **Source** pages show the implementation and accessibility attributes at the checked-out revision.

Run `pnpm exec playwright install chromium --only-shell` once, then `pnpm test:stories` to exercise the documented interactions and axe checks. See [the Storybook guide](LovelyGit/Frontend/stories/README.md) for the full workflow.

## Releases

The [release workflow](.github/workflows/release.yml) packages x64 and ARM64 builds for each supported OS. Before tagging a release, follow the [illustrated signing guide](docs/releasing/README.md) for [Azure](docs/releasing/windows.md) and [Apple](docs/releasing/macos.md).

Licensed under the [MIT License](LICENSE).
