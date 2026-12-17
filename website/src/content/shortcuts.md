# Keyboard shortcuts

Navigate repositories, run commands and review changes without reaching for the mouse. These shortcuts apply inside the desktop app.

## Open the command palette

Press **Ctrl+K** on Windows or Linux, or **⌘K** on macOS. The toolbar command icon opens the same palette. Type part of an action, move through matches with **↑** or **↓**, and press **Enter**. **Escape** closes it.

![The command palette lists actions available for the current checkout.](/screens/palette.png)

- **Open Working Changes** shows pending edits. **Search Commits** searches the current repository. **Refresh Repository** rereads the graph and file changes.
- **Copy Repository Path** copies the location. The file manager and terminal commands open it outside LovelyGit.
- **Create Branch**, **Manage Remotes** and **Manage Stashes** open their respective workflows. **Open Settings** shows preferences.
- The remote website command needs a supported remote address. The available commands depend on the current tab and Git state.

## Switch repositories from the keyboard

Open the command palette with **Ctrl+K** or **⌘K**. Type `@` or select **Repositories** to hide actions. Type a name or part of a path, then use **↑** and **↓** to choose a tab. **Enter** switches to it and **Escape** keeps your current tab.

For example, `@harbor` puts **Harbor** ahead of **Harbor Docs**. If two projects share a name, try `@team/harbor` or `@harbor team`. Either slash style works. To search for a name that starts with `@`, type it twice.

## Navigate lists and dialogs

**Ctrl+F** opens commit search. Use the arrow keys in results and **Enter** to inspect a match. Tab through interactive controls and use **Shift+Tab** to go back. In a focused scrolling list, try **Page Up**, **Page Down**, **Home** and **End**.

In a confirmation, read the focused action before pressing Enter. **Escape** usually cancels a pending decision. Once a write starts, wait for the result. Closing an overlay cannot undo a completed Git command.

## Search this manual

On the website, press **Ctrl+K** or **⌘K** and search for a task, such as `stage a line` or `restore stash`. Arrow keys select a result. Enter opens the matching section. The site search reads the published manual and has no access to your repositories.
