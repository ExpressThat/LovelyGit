# Patches and archives

Share a commit as a patch, export a snapshot or preview an incoming diff before applying it to your checkout.

## Export a commit

![A commit’s context menu offers patch and archive exports.](/screens/commit-menu.png)

- **Copy commit as patch** puts the patch on the clipboard. Review it for private content first.
- **Save commit as patch** writes a patch file to a destination you choose.
- **Export commit archive** saves the file snapshot at that revision. It does not include the complete Git history.
- Select multiple commits with **Ctrl** or **⌘** while clicking, or **Shift** for a range. Open **Patch series** to copy or save the selected patches. Check the selection and order.

![The patch preview shows a file summary and controls for reversing or staging the changes.](/screens/patch.png)

## Apply a patch

Choose **Apply patch** on the toolbar and select a unified diff or patch up to 20 MiB. Check the file list and line counts. **Reverse patch** shows the inverse additions and deletions. **Stage applied changes** updates both the index and the working tree. Leave it off to edit the working tree alone.

The preview summarizes text changes. Read the original patch before applying unfamiliar changes, especially binary changes or file operations. Large previews list up to 5,000 files. Press Tab to reach the scrolling list and use the arrow keys or Page Down to review it.

Switching tabs clears the review. If the file, checkout, branch or commit changes, cancel the preview and choose the patch again. If a command times out or the drive disconnects during application, inspect the files and index before retrying.

## Check the outcome

Inspect the affected files in [Working Changes](/docs/staging). With staging enabled review the staged diff too. A patch against a different version of a file may fail because its surrounding text no longer matches. Check your branch and base revision before trying to apply it again.
