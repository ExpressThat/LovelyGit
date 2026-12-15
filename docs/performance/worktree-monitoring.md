# Opening and monitoring linked worktrees

**Watch the selected worktree and avoid scanning refs on tab switches** follows `ab9b9c87`. This change affects startup of the active repository watcher and the notifications used to refresh history, references and status.

## Measurement

`WorkingTreeWatcherStartupTests` warms a watcher on an empty checkout, deselects it, then adds 100,000 branch names via `PackedRefFixture` and 512 loose tags. The tags exercise the previous file-by-file enumeration. The test times three select/deselect pairs, including opening and closing file watchers. It excludes fixture preparation, graph construction and UI rendering.

| Local Windows Debug sample | Elapsed for three pairs | Allocated bytes |
| --- | ---: | ---: |
| Original full reference snapshot | 823.13 ms | 952,896 |
| Event-driven reference tracking | 1.78 ms | 16,680 |

Run the official gate with `--filter FullyQualifiedName~WorkingTreeWatcherStartupTests`. The fixture checks the allocation ceiling, ownership of watcher handles and absence of synthetic graph notifications. These samples do not predict the full tab switch time or performance on other machines.

## Costs and behavior

- The selected checkout supplies HEAD, index and bisect state. Branches, tags, packed refs and objects belong to the common directory.
- Opening the watcher fingerprints only the selected HEAD, with a 4 KiB read limit. A single reusable timer groups ref bursts. A pending tick cannot publish for a different tab after a switch.
- A byte-identical HEAD rewrite is ignored. A completed ref rewrite can trigger one extra refresh even if its bytes are identical. Reading every ref to rule this out imposed a repository-wide cost on both activation and each burst. Lock files alone do not request a refresh.
- When the index or HEAD changes in the same batch as working files, the badge waits for status. This keeps checkout writes out of the local edit count. In the desktop app, switching a linked worktree between two revisions twice left the badge clear. Editing the file then showed one change.
- While a checkout is unavailable, recovery watches cover the saved folder, its Git pointer and reachable metadata locations. Temporary watches are released on recovery, deselection or disposal. A healthy regular Windows checkout still uses two watchers and retains no per-ref table.
- The Git CLI is never required for these checks. A disconnected volume or inaccessible parent still requires focus or manual retry if Windows cannot supply a filesystem event.
