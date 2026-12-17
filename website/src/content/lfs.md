# Git LFS

Manage large binary assets separately from normal Git blobs. Git commits small pointers and Git LFS stores the corresponding file contents.

## Set up large-file tracking

![The Git LFS panel shows initialization status, object transfers, cache pruning and tracked patterns.](/screens/lfs.png)

Open **Git LFS** in the toolbar. If initialization is required, choose **Initialize** and confirm the resulting status. Ensure your remote supports Git LFS and check any quotas before publishing large files.

Enter a pattern such as `*.psd` and choose **Track pattern**. Inspect the resulting .gitattributes change, then stage and commit it with the relevant files. Adding a pattern does not migrate old history. Removing a pattern also leaves earlier commits intact.

## Retrieve the contents

**Fetch objects** downloads LFS objects into local storage. **Pull objects** also populates the working files with the available contents. If a file still contains a pointer, confirm access to the LFS endpoint and check whether its object was uploaded.

## Manage Git LFS

Use **Git LFS** to initialize local hooks, track a pattern such as `*.psd`, or manage the local object cache. **Filter tracked patterns** searches the first 10,000 distinct patterns in the root `.gitattributes`. LovelyGit checks edits beyond that limit too. **Refresh** reads the latest state without repeating a command.

If the folder disappears during a command, reconnect the original checkout and review its files before retrying. Git LFS may have finished. The checkout stays reserved while Git runs, so other tabs remain usable. Before pruning, press **Escape** to cancel or confirm to remove unused local objects. Switching tabs dismisses a pending confirmation.

## Before pruning

A local object cache can take significant space. Confirm that important assets are available elsewhere before deleting unused copies. You may need to download objects again when switching to an older revision. If the server no longer has an object, another clone or backup may be the only source.
