# Switching between a branch and tag with the same name

Windows WebView2, 15 December 2026. CMG attached to the compiled desktop at 1440×1000 before the first interaction. The checkout commands are from `350c75ab`. This run also exercised the default desktop database constructor after adding explicit paths for test databases.

## Reproduction

Use a new temporary directory and set `LOVELYGIT_DATA_DIRECTORY` to an empty sibling of the disposable checkout. Keep the checkout out of existing repositories. Use the repository's visual-test helper and CMG diagnostics.

1. Create a repository on `main` using **New Repository**. Tag the initial commit `harbor`. Create a local branch also called `harbor`, commit a file there and return to `main`. Add an untracked note.
2. Choose **Switch branch** and select **harbor**. Verify symbolic HEAD, the new file and the note.
3. Right-click **harbor** under **Tags** and choose **Checkout harbor detached…**. Check the confirmation and select **Checkout detached**. Verify detached HEAD and both branch tips.
4. Switch to `main`. Open the tag dialog again and remove only the disposable tag outside the app before confirming. Verify the error and the unchanged branch, working files and index. Restore the tag at the original commit and retry in the open dialog.
5. Rename the checkout directory outside the app. Check **Repository unavailable**. Restore the same directory, wait for the graph to return, then remove the test tab.

## Results

The branch reached `b7fb859` and the tag reached `075b4f3`. The missing tag produced an invalid-reference error, left HEAD on `main` and kept the dialog open. Retrying after restoration succeeded. Git status continued to show just the untracked note, and its contents were unchanged. Both branch tips stayed in place.

The unavailable view disabled repository commands and offered recovery actions. Restoring the directory reloaded the graph with both commits and the detached HEAD indicator without a click. The tag dialog snapshot included **Checkout detached** and **Close**. CMG reported zero page errors and zero error-level console entries. This exercise did not include physical keyboard or screen-reader testing.

Local evidence includes `artifacts/switch-branch.png`, `switch-tag-dialog.png`, `switch-tag.png`, `switch-stale.png`, `switch-offline.png` and `switch-recovered.png`, plus the tag dialog and recovery accessibility snapshots.
