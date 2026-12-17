# Workspace and tabs

Learn what each area of the desktop window controls, how tabs remember your projects and which commands affect the selected checkout.

## Read the workspace

![Aurora on main with the Refs panel open and Worktrees collapsed.](/screens/graph.png)

- **Tabs** identify saved repositories and linked working folders. Select a tab to change context. Use the plus button for a new tab. Drag a tab to change the order.
- **Branch selector** shows your current branch. Open it to filter, switch, create a branch, merge or rebase. Check this label before writing changes.
- **Refs** lists worktrees, branches, tags and stashes when available. Filter by name, expand groups or collapse the panel for a wider graph. Drag the dividers to adjust space.
- **Commit graph** connects commits to their parents. Select a row for details or right-click for actions.
- **Details panel** opens on the right. It can show a selected commit or your current uncommitted work. Opening a file puts the diff alongside that panel.

## Use the toolbar

From left to right after the branch selector, the downward and upward arrows [fetch or pull and push](/docs/sync). Their small chevrons reveal more actions. The antenna opens [remotes](/docs/remotes). The file button opens [Apply patch](/docs/patches).

**Terminal** opens a shell in the selected working folder. **Remote** opens the repository on the configured hosting site when LovelyGit can resolve a web address. These labels may disappear in narrow windows. Hover over an icon to check its action.

The right-hand tools open the [command palette](/docs/shortcuts), [bisect](/docs/bisect), [Git LFS](/docs/lfs), [sparse checkout](/docs/sparse), [submodules](/docs/submodules), [search](/docs/search), [Working Changes](/docs/staging) and [settings](/docs/appearance).

## Keep context across projects

A tab points to one folder. Use [worktrees](/docs/worktrees) if you need two branches of the same project open at once. Commands such as commit and push reserve their checkout until Git finishes. Switch to another tab to keep working.

## Close a repository safely

Tab from a repository name to its close button. For a tab without a draft, confirm **Sure?** or press Escape to cancel. Closing a tab removes it from recent repositories. Files on disk stay in place.

If you have an unsent message, **Keep repository** preserves it. **Discard draft and remove** clears both regular and amended messages for that repository after removal succeeds. The same warning appears when removing a recent repository or an unavailable folder. While a commit is pending, wait for it to finish before closing the tab.

Drafts live in memory. Copy any text you need before quitting LovelyGit.

## Read notifications while committing

While **Working Changes** is visible, notifications appear below the panel title. Hover over the messages or focus a **Dismiss notification** button to pause the timer. Tab through the stack and use Enter or Escape on the focused button to dismiss one message. Error messages use an alert, and progress and success messages use a status announcement.
