# Reviewing working tree changes before discard

**Recheck file contents before discarding and await Git's result** follows `90ad2ec6`.

Before this change, confirmation sent filenames without reading file contents. The desktop bridge returned before Git had finished. A regression test changed four bytes while preserving both file size and write time. The old path discarded the newer edit in both the tracked and untracked cases.

The new path reads the selected files, HEAD and index when opening the dialog and again before starting Git. It hashes contents with SHA-256 using a pooled 64 KiB buffer. Each review returns a fixed-size digest to the UI. The operation retains the selected paths, with no cached copies of file contents. Time grows with the total bytes selected plus the size of the index. A mixed discard reads the untracked files once more after restoring the tracked group, before deleting anything. There is no extra Git process for review and no per-file hashing during ordinary status refreshes.

The regression fixture in `WorkingTreeDiscardReviewTests` reads an 8,388,609-byte untracked file alongside a small tracked edit. Its first review took 27.93 ms in one local Debug suite. Changing only the last byte invalidated confirmation and preserved both files. This is an individual sample. A slower drive, large checkout or many files may take longer. Cancel stays available while verification runs.

The confirmation check and Git's filesystem writes are separate operations. The review reduces the window for conflicting writes. It cannot lock out another editor during the Git commands or make a mixed restore and clean atomic.
