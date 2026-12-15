# Opening and monitoring linked worktrees

**Watch the selected worktree and avoid scanning refs on tab switches** (`8332902a`) follows `ab9b9c87`. This change affects startup of the active repository watcher and the notifications used to refresh history, references and status.

## Measurement

`WorkingTreeWatcherStartupTests` warms a watcher on an empty checkout, deselects it, then adds 100,000 branch names via `PackedRefFixture` and 512 loose tags. The tags exercise the previous file-by-file enumeration. The test times three select/deselect pairs, including opening and closing file watchers. It excludes fixture preparation, graph construction and UI rendering.

| Local Windows Debug sample | Elapsed for three pairs | Allocated bytes |
| --- | ---: | ---: |
| Original full reference snapshot | 823.13 ms | 952,896 |
| Event-driven reference tracking | 1.78 ms | 16,680 |

Run the official gate with `--filter FullyQualifiedName~WorkingTreeWatcherStartupTests`. The fixture checks the allocation ceiling, ownership of watcher handles and absence of synthetic graph notifications. These samples do not predict the full tab switch time or performance on other machines.

## Costs and behavior

- The selected checkout supplies HEAD, index and bisect state. Branches, tags, packed refs and objects belong to the common directory.
- Opening the watcher reads only the selected HEAD, with a 4 KiB limit, plus the common config for detached IDs. A single reusable timer groups ref bursts. A pending tick cannot publish for a different tab after a switch.
- A byte-identical HEAD rewrite is ignored. A completed ref rewrite can trigger one extra refresh even if its bytes are identical. Reading every ref to rule this out imposed a repository-wide cost on both activation and each burst. Lock files alone do not request a refresh.
- When the index or HEAD changes in the same batch as working files, the badge waits for status. This keeps checkout writes out of the local edit count. In the desktop app, switching a linked worktree between two revisions twice left the badge clear. Editing the file then showed one change.
- While a checkout is unavailable, recovery watches cover the saved folder, its Git pointer and reachable metadata locations. Temporary watches are released on recovery, deselection or disposal. A healthy regular Windows checkout still uses two watchers and retains no per-ref table.
- The Git CLI is never required for these checks. If the selected checkout or its Git metadata cannot be watched, the [drive recovery fallback](#unwatchable-drives) checks availability in the background.

### Restoring a directory tree

In **Recover saved checkouts and linked metadata when ancestor folders return** (after `f4dcd811`), `RepositoryPathRecoveryTests` starts with two missing directories above the selected checkout. The old code registered zero watches, and all four restore tests failed. A single nonrecursive watch now follows the next missing name, even if the whole project returns in one rename. A linked worktree can also wait for its external admin or common directory. The tests check the saved repository ID, file and graph notifications, unrelated names, tab switches and release of all watches.

This adds no polling or Git process. The first attempt let the queued ancestor event reopen an already recovered checkout and lose the first edit after a manual retry. The retry now supersedes that pending refresh. Three healthy select/deselect pairs took 1.92 ms and allocated 16,440 bytes in the full Windows Debug suite.

### Unwatchable drives

**Recover the selected repository when drive notifications are unavailable** follows `8953831a`. The previous recovery code checked every parent on a disconnected drive and then stopped waiting for that checkout if no directory could be watched. The new lookup checks the immediate parent first. On failure it checks the volume root and uses a binary search over directory boundaries to locate the nearest accessible parent.

`DirectoryWatchTargetTests` uses a simulated 1,024-component path and counts calls to the directory lookup. These results cover selecting a watch target only. The counts exclude opening the watch, handling races and validating Git metadata.

| Fixture | Previous checks | Current checks |
| --- | ---: | ---: |
| Accessible parent | 1 | 1 |
| Disconnected volume | 1,025 | 2 |
| First 77 directories reachable | 948 | 12 |

The selected tab creates a single one-shot timer only if a required recovery watch cannot be installed. A check reads the saved repository metadata outside the watcher lock and tab switch gate. Failed checks back off from two to 30 seconds. Slow checks cannot overlap within that timer. Switching tabs discards late results. An OS read already in progress may still finish after deselection.

In two complete Windows Debug runs, the three healthy select/deselect pairs described above took 1.86 and 1.97 ms with 17,064 bytes allocated in each run. The earlier runs measured 1.89–2.02 ms with 17,040 bytes. The additional reference per selection costs eight bytes on this machine. These measurements do not predict connection time for a physical drive or network share.

### Checking the selected HEAD

**Detect damaged HEAD files and reopen saved tabs after repair** follows `9199b798`. A saved tab used to check only whether HEAD existed, while the watcher hashed its raw bytes. Both now validate the bounded UTF-8 text. The watcher retains one decoded HEAD string in place of the hash. For an unchanged detached ID it reuses the previous validation unless the shared config changed. A fresh availability check validates the format again. Large config files can cost more on detached checkouts.

On the symbolic HEAD fixture above, three select/deselect pairs took 1.92 ms and allocated 16,440 bytes before this change. Two full Debug runs took 2.02 and 1.89 ms and allocated 17,040 bytes each. The extra 600 bytes across three activations pay for validation, with no extra Git process or reference scan. This measurement excludes detached config reads. The linked worktree tests exercise object format changes and verify that an ordinary identity edit does not invalidate history or status.

## Bounded Git directory pointers

**Reject damaged Git directory pointers and watch for repairs** follows `8332902a`. Repository discovery and the worktree list now share the same `commondir` reader. A malformed pointer leaves the selected tab recoverable. The watcher keeps the admin directory so it can detect an in-place repair even at startup.

The oversized-pointer tests feed each reader a valid path followed by 256 KiB of spaces. Previously the readers decoded the entire file and silently trimmed the padding. They now check the file length before allocating the input buffer, reject pointers larger than 128 KiB and decode valid UTF-8 paths without removing spaces from directory names. The limit leaves room for extended Windows paths. Each accepted pointer needs a byte array of its file length and a decoded path. No Git process is started.

In the regular checkout fixture above, three watcher select/deselect pairs took 1.86–1.90 ms with 16,680 bytes allocated before this check. Two full runs after the change recorded 1.92–1.96 ms and 16,392 bytes. This is a check on ordinary checkout overhead. The fixture does not read a linked worktree pointer.

## Independent worktree rows

**Isolate damaged worktrees and bound sidebar metadata reads** follows `78f63ff7`. The refs panel reuses the resolved common directory and reads the selected branch from the worktree list. It no longer opens the primary HEAD twice. One inaccessible sibling cannot cancel the remaining parallel reads.

`RepositoryRefsPerformanceTests.LargeWorktreeMetadataRead_RemainsResponsive` times ten warm native list reads in a disposable repository with 200 linked registrations and 100 lock notes. On Windows Debug the focused runs recorded 157.66 ms and 3,315,920 allocated bytes before the change, then 99.02 ms and 3,307,360 bytes afterwards. This measures the native list, excluding rendering and fixture setup.

- Open each required metadata file once, size the read from its handle, and reuse the list capacity. Keep the small read on the stack. The unusual larger input uses one bounded array. The 4 KiB HEAD limit matches repository validation. Backlinks and lock notes have a 128 KiB limit.
- The earlier candidate decoded a lock note before trimming its newline and grew the result list incrementally. It allocated 3,374,088 bytes on the same fixture. Trim ASCII padding before decoding and reserve room for the known registrations.
- A missing or malformed backlink produces no usable path. Conflicting rows and unreadable sibling HEADs reserve their paths for command validation but stay out of the sidebar. A lock with an unreadable reason remains a lock. The 256 KiB malformed-input checks cover both notes and backlinks.

## Live sibling updates

**Refresh worktree rows after external repairs without reloading history** follows `8b703c0b`. The selected tab already watches the checkout recursively on Windows. Linked checkouts now watch the shared worktrees directory recursively in place of the individual admin folder. This covers siblings without a handle per checkout. A separate Git directory outside that registry keeps its own admin watch.

Before this change the desktop still showed two rows 1.5 seconds after repairing the third registration. Creating a tag forced an unrelated graph refresh to expose it. After the change, CMG observed the repaired third row and updated lock reason at the 670 ms check, with no ref changes. These are observation points, not latency measurements. The same keyboard-focused button survived both removing and restoring the adjacent row.

- The existing 200 ms timer combines registry events. When only sibling metadata changes, one native scan produces a worktree list. Its memory and message size scale with registrations. Sibling index writes, reflogs and lockfile staging are ignored. A simultaneous ref change uses the ordinary full refresh.
- `WorkingTreeLocationTests` exercises primary and linked tabs, registration repair, lock edits, branch changes, removal, tab switches and mixed events. Isolated sibling changes produce zero graph or working-tree invalidations. The frontend tests verify that cached updates send zero requests and that an older full read cannot overwrite newer rows.
- In the two full runs after adding live updates, ten 200-worktree reads took 118.98 and 102.06 ms, allocating 3,307,360 bytes each time. The three ordinary watcher select/deselect pairs took 1.83 and 1.90 ms, with 16,416 bytes allocated in each run.

## Saved checkout identity

Commit **Keep saved repository commands off replacement checkouts**, based on `e105abdc`. A saved path alone allowed both commit and worktree removal callbacks to run on a replacement before a watcher notification. `CheckoutIdentityTests` reproduces those cases with identical HEAD values and verifies the files remain untouched. The Windows desktop check used a copy at the same path and the same commit. Retry kept the replacement unavailable. Reconnecting the moved original restored the graph.

- The path index stores a checkout directory ID, the administrative Git directory ID and, for a linked worktree, the separate common Git directory ID. Existing entries bind on their first successful inspection. Listing saved tabs and rebuilding the path index do not visit every checkout.
- Before returning a checkout to a command, the store checks its directories again. A commit and a worktree removal also verify the reserved checkout before dispatch. Reconnecting writes the new path and identity in the same database transaction. Forgetting a tab and monitoring its saved location remain possible offline.
- These checks depend on filesystem IDs. Recreating a directory can require a fresh tab. The check does not authenticate repository history, detect an in-place rewrite of the same directories or lock out an external replacement after a command has started. An explicit reconnect accepts the chosen checkout. Older tabs cannot identify replacements that predate their first successful inspection.
- Directory queries use native handles on Windows, statx on Linux and stat on macOS. The Windows implementation prefers a 128-bit file ID and falls back to the legacy volume and file index. A missing identity prevents verification. No Git subprocess, recursive enumeration or long-lived directory handle is needed.

`CheckoutIdentityPerformanceTests` measures 200 lookups of one warmed saved tab with a regular local checkout. In a focused Windows Debug run, raw database reads took 0.37 ms and allocated 92,800 bytes. The initial protected implementation took 32.46 ms and allocated 710,400 bytes. Formatting into a fixed stack buffer for comparison took 31.75 ms and allocated 585,600 bytes. That adds about 0.16 ms per lookup locally. Network storage may cost more. The fixture checks that swapping the directory immediately after the loop still blocks the next command.

The OS layouts follow the [Windows file information definitions](https://learn.microsoft.com/en-us/windows/win32/api/fileapi/ns-fileapi-by_handle_file_information), [Linux statx header](https://github.com/torvalds/linux/blob/master/include/uapi/linux/stat.h) and [Darwin stat header](https://github.com/apple-oss-distributions/xnu/blob/main/bsd/sys/stat.h).

## Remote operations on saved checkouts

Commit **Reserve remote operations and recheck the saved checkout before each Git command**, based on `8c9bef83`.

`CheckoutIdentityPerformanceTests.RemotePreflightStaysBoundedAndChecksLaterSteps` compares the previous saved-ID lookup plus native discovery with the reserved path, including an availability and identity check. Both use the same disposable local Windows checkout with an unborn symbolic HEAD. The measurement excludes the Git process, hooks, network and WebView.

| Release, 100 warmed checks | Elapsed | Managed allocations |
| --- | ---: | ---: |
| Previous lookup and discovery | 26.19 ms | 279,200 B |
| Reservation, metadata and identity verification | 30.03 ms | 339,904 B |

The added safety cost averaged about 0.04 ms and 607 bytes per command in this sample. Slow or disconnected filesystems can cost more. The test limits allocation and verifies a damaged HEAD is detected between steps. It imposes no single-run timing threshold.

The reservation holds one normalized path key through fetch, pull, push or editing a remote. The global registration lock is released before filesystem checks and Git execution. Every subsequent Git command rechecks the original checkout, including cleanup after a failed add. This closes a gap between commands without starting another Git process for verification. External changes can still occur after verification or during a running Git process.
