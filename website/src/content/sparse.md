# Sparse checkout

Keep only the parts of a large project that you work on. Sparse checkout changes the files present on disk while preserving the project’s history.

## Open the selection

![The sparse checkout editor with Cone mode enabled and a list of directories.](/screens/sparse.png)

Open **Sparse checkout** from the repository toolbar. The selection affects the files in this working tree. The repository keeps its history.

## Choose directories

Leave **Cone mode** on and enter one repository-relative directory per line. For example, to keep the desktop app and shared documentation, enter

```text
apps/desktop
docs
```

Git also includes files directly in the root and in each parent directory, such as `apps/README.md`. It can remove other tracked files from disk until you expand the selection again.

Select **Enable sparse checkout** or **Apply selection**. To bring all tracked files back, choose **Restore full checkout** and confirm **Restore all files**. This can require more disk space. **Keep sparse checkout** cancels the restore.

The confirmation opens with **Keep sparse checkout** focused. Press Escape to cancel or Tab to review **Restore all files**. Once Git starts changing files, wait for it to finish. A successful restore returns focus to the empty directory editor.

## If LovelyGit warns about ignored files

Git can delete ignored files inside a tracked directory that leaves the cone. Local configuration, generated assets and caches can all be affected. A clean Git status does not mean those files are backed up.

LovelyGit checks ignored paths before a cone change. If it names a file such as `src/feature/dev.local`, keep `src/feature` in the selection or move the local file somewhere outside the checkout. Review the rest of the directory too. The message gives one example and more files may be affected. The editor keeps your draft so you can correct it and apply the selection again.

The check is conservative. It can stop an operation that Git would have allowed, for example when another untracked file might keep the directory on disk. Avoid concurrent edits and save anything important first. Another program can change files after the check finishes.

## Use ordered patterns

Turn off **Cone mode** for Git ignore-style patterns. Use forward slashes. Order matters when including a path again after an exclusion. For example, these rules include the directories in `src`, exclude `src/other`, then include it again.

```text
/src/
!/src/other/
/src/other/
```

Use `\#` or `\!` for a literal leading number sign or exclamation mark. Blank lines and comments alone cannot be applied.

## If the drive goes offline

When LovelyGit cannot confirm the active selection, it hides the editor. **Retry** reads the current settings without repeating the previous change. If Git timed out, let it finish before checking the selection. Switching repositories closes the editor and cancels any unconfirmed restore.

Reconnect the original working tree and check its files and active sparse settings before trying again. Git might have completed while the drive was disconnecting. A different checkout at the same path cannot stand in for the saved one. See [Recover a missing repository](/docs/recovery).
