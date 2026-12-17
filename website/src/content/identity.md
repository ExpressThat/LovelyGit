# Identity and signing

Choose the name and email stored in future commits and decide whether Git should add a cryptographic signature.

## Edit the author

![The commit identity editor displays the source of the saved name and email.](/screens/identity.png)

In **Working Changes**, expand **Commit staged changes** and check the name and email beside the pencil button. Select **Edit commit identity** to review both fields. You can do this before staging any files.

Each field shows where its saved value came from. For instance, **Worktree** beside the name and **Environment** beside the email explain a **Mixed Git settings** summary. These labels describe the saved values while you type.

Press Tab to move from **Name** to **Email** and Enter to save. Escape cancels an unsaved draft and returns focus to the pencil. Switching repositories also closes the draft. While Git is writing the change, the editor stays open and prevents a second submission.

- **Save for this repository** updates `user.name` and `user.email` together in the repository’s shared Git config. Linked worktrees use this file too.
- **Use Git defaults** removes the direct repository values. Your global settings, included profiles, signing keys and remote URLs stay in place. If there are no defaults, configure a name and email before committing.

A change affects future commits. Existing commits keep their recorded authors.

## When the displayed name is unexpected

Git can take the name and email from different settings. Check for a worktree-specific `config.worktree`, an included profile, `author.name` or `author.email`, and environment variables such as `GIT_AUTHOR_NAME`. A branch profile matching `topic/*` covers `topic/one`. Use `topic/**` or `topic/` to include `topic/one/two`.

If another setting would override the requested identity, LovelyGit can refuse the edit before publishing it. Review the named settings first. For complex conditional includes, compare the summary with Git in the selected working tree. Run the following commands in the same environment as LovelyGit.

```sh
git var GIT_AUTHOR_IDENT
git config --show-origin --get-all user.name
git config --show-origin --get-all user.email
```

These commands can print personal details and local paths. Review the output before sharing it.

## When a save is interrupted

If a commit is in progress, wait until it finishes. If Git reports a lock, check for another active operation before taking any action on the lock file.

After a validation error or a locked file, the editor keeps your draft for correction or retry. If the result is uncertain, **Reload identity** reads both fields without resending the previous change. A timeout can leave Git running, so wait for it to finish before you reload.

LovelyGit prepares the pair in the common Git directory. It checks that the original checkout and config still match before replacing the file. If the drive disconnects, [reconnect that working tree](/docs/recovery) and check both fields before retrying. A write may already have finished.

An interrupted operation can leave a private `.lovelygit-identity-*` copy or a `config.lock` in the Git directory. These files can contain the full repository configuration. Keep them private and check for outstanding edits before cleaning up.

## Sign commits

![The Git page sets the signing default for new and amended commits.](/screens/git-settings.png)

Enable **Sign commits by default** under **Settings → Git** or change **Sign this commit** in the composer. Git must already have access to your configured GPG or SSH signing key. Your author email and the signing key are separate settings.

If signing fails, check the key, agent and any pending passphrase prompt. Verify the commit history before retrying a timeout. Changing repository author details will not repair a missing key.
