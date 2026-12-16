# Commit search on saved checkouts

**Keep commit search tied to the saved checkout and release idle Git readers** follows `98af1448`.

Search registers cancellation before looking up the saved entry. It verifies the same checkout before scanning and again before returning results. It passes the resolved directories to the native parser and acquires no write reservation. The final check adds filesystem and saved-index reads. Search starts no Git processes.

A partial search can retain its traversal position, reference map and best matches for 30 seconds. Previously a retained reader could prevent Windows from renaming the repository. The packed regression reproduced an access-denied exception on both moves. The session now closes pack, index and commit-graph readers before retention. A subsequent scan pays to reopen readers as needed. It still checks the reference fingerprint before continuing.

## Windows Debug measurements

The preview fixture builds 100 author-filtered rows with a short multiline body and no refs. Thread-local allocation fell from 55,200 to 23,200 bytes. A bounded 182-character stack buffer collapses whitespace and avoids cutting surrogate pairs. The row uses its existing ref list and takes at most four names. A missing excerpt falls back to the subject.

The expansion fixture searches 66 commits with 4,000 extra branches. The first request scans 64 and returns 50. Requesting 100 continues to the end and returns all 66 in order. These measurements cover the native service with direct path discovery, excluding the saved database and desktop transport. Process-wide allocations include concurrent runtime work.

| Expansion | Time | Managed allocation |
| --- | ---: | ---: |
| Loose objects before the changes | 13.16 / 13.59 ms | 141,016 / 129,400 bytes |
| Loose objects after | 13.34 / 14.93 ms | 120,576 / 119,944 bytes |
| Packed objects before releasing idle readers, focused sample | 6.74 ms | 94,416 bytes |
| Packed objects after | 7.32 / 7.80 ms | 115,464 / 116,808 bytes |

Paired samples come from complete backend runs. The single packed sample quantifies the trade-off but cannot establish a timing trend. Keeping the handles open saved some allocations at the cost of blocking a folder move on Windows.

## Fixture and isolation

The shared template imports 66 commits once and gives every case its own checkout. Keeping the import packed reduces the copied object files to one pack and one index. The session test class took 6.1 and 7.7 seconds with the new regression cases on loose histories, then 1.0 and 1.2 seconds on packed histories. These classes run in parallel with other tests, so their savings do not translate directly into wall time. A separate loose-object benchmark preserves the original storage layout.

The packed fixture also exposed a race in the 129 MiB direct-read test. During its 15 ms window a concurrent deep search read a 2,948-byte index. The shared page cache grew by exactly 2,948 bytes. The large-index check now runs in the isolated performance collection. It requires the same exact cache weight before and after opening and reading the index, plus zero managed bytes on the warmed synchronous lookup. The regular small-index and cancellation tests remain parallel.

The full 2,217-test runs took 56.3 and 56.4 seconds inside VSTest. The complete gate including build and cleanup took 66.1 and 64.4 seconds. It remains above the one-minute target. The previous 2,200-test runs took 63.5 and 63.3 seconds overall.

## Stopping and retrying from the desktop

**Stop and retry native history searches and flag unreadable commits** follows `ed789169`.

Clearing or replacing an in-flight query previously hid its results while the native reader could run until the next request or its traversal limit. In the controlled pending-response test the cancellation count went from zero to one for both edits. A query invalidated during the 140 ms debounce starts no reader. A completed partial search still continues into a deeper scan without cancellation. Stop releases progress, so an explicit retry after stopping starts a fresh scan with the same criteria.

CMG exercised the production frontend in a Windows Debug WebView2 session. The disposable checkout contained an initial commit and 45,000 imported commits. With the author filter set, stopping a deep search for the second commit updated the dialog in 3.2 ms in one sample, measured from the click to the DOM update. This measures UI feedback only. A retry scanned all 45,001 commits and Enter opened the hash reported by Git.

When the pack index was temporarily unavailable, search used to report zero results from zero commits. It now reports the read failure. With one unreadable branch and a healthy branch, it keeps the healthy results and warns about incomplete history. The native reader counts distinct unreadable branch, HEAD or stash targets during its existing traversal. Tag-only targets may be non-commits. Incomplete traversal state is discarded so a repaired pack is discovered even if refs have not changed. This can repeat work on retry and avoids retaining an incomplete search. No Git process is added.
