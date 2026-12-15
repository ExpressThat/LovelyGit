# Verified patch input and destination

Commit **Bind patch reviews to exact bytes, checkout and HEAD and protect tab switches** follows `c533dbf6`.

## What changed

Opening a patch takes a native HEAD reading before the picker and verifies the target again after parsing. The preview hashes the raw stream while the existing text parser counts lines. It returns a SHA-256 review ID covering the content, file path, checkout path, directory identities, branch or detached HEAD and commit ID. The token travels with the preview. No temporary patch copy, database record or outstanding checkout reservation survives while the user decides.

Applying a patch reserves just the selected checkout. It reads the patch into one owned byte array limited to 20 MiB, closes the file, and verifies the saved checkout, current HEAD and review ID. An external replacement after this point cannot change Git’s input. Git reads the array on standard input in a single `git apply` process with optional `--index` and `--reverse`. No extra preflight process is needed. A failed post-operation checkout check tells the caller to inspect the original folder.

Before this change Git reopened a mutable file path and the host did not allocate the input array. The extra read and bounded array are deliberate. Rewinding and streaming a file handle could still admit concurrent edits on filesystems without mandatory locks. Maximum-sized applies can put pressure on the large object heap, and simultaneous applies in different checkouts can each own an array. No patch buffer is retained by the review between operations.

The check is a stale-review guard. Git remains responsible for conflicts and index consistency. Another process can still switch branches after the final native check. Avoid simultaneous external edits while Git is running.

## Measurements

Windows Debug, `PatchPreviewPerformanceTests.ReadAsync_PreviewsLargePatchWithinInteractionBudget`, 300,000 removed and 300,000 added lines, 10,800,064 bytes. The preview measurement covers parsing and hashing after the picker. The snapshot measurement covers reading, hashing, test checkout resolution and HEAD verification. Both exclude the OS dialog, saved repository database, Git process and UI rendering. The allocation counter is process-wide in the isolated performance collection.

| Sample | Preview time | Preview allocation | Snapshot time | Snapshot allocation |
| --- | ---: | ---: | ---: | ---: |
| Earlier full run at `c533dbf6` | 88.53 ms | 403,480 B | No snapshot | No snapshot |
| Verified full run 1 | 69.23 ms | 566,416 B | 10.03 ms | 10,818,752 B |
| Verified full run 2 | 65.66 ms | 568,896 B | 9.45 ms | 10,818,384 B |

The streaming reader now uses a 32 KiB buffer. The hunk parser counts changed text directly while line ranges are active. These samples include all changes together and cannot separate their individual effects. They show higher preview allocation and a new bounded apply cost. They do not establish a general speedup. The test still requires the preview to finish in under 150 ms and allocate below 2,000,000 bytes. The snapshot must allocate less than file length plus 1,000,000 bytes.

Two full runs passed 1,918 backend tests in 53.98 and 55.51 s of VSTest time. Including build and teardown, the gates took 78.45 and 64.92 s. Patch tests share a seed with tracked files and refresh copied index stat data only when preparing the staged scenarios. The two-file rejection tests check Git’s error names the later failing path.

## Failure cases

Before verification, edited files with preserved timestamps, missing reviews, a different saved checkout and a busy checkout all wrote files during tests. A second experiment switched HEAD while the picker was open or during handoff. Checking the directory alone allowed all four switches. Review now rejects branch changes at the same commit, detachment and tip changes.

The real WebView2 workflow changed a two-line patch without changing file length or modification time. Applying the old preview preserved the index checksum and wrote no file. A fresh selection of the original patch staged exactly one new file with two lines. Automated tests cover a replacement after the bytes were copied, a checkout going offline after Git succeeds and cancellation before handoff.
