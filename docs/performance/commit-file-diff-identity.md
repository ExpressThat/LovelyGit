# Commit file diff cache identity

**Bind commit file diffs to verified checkouts and both sides of a rename** follows `68fca16b`.

## Reproduction and behavior

A first-parent comparison of `sample.txt` against `before % 日本語.txt` used to satisfy a later request for the same destination against its own previous version. The pending-save test kept the first write stalled. A separate BLite test persisted both comparisons and reopened the database with the object directory unavailable. Both tests now read the expected old text, `legacy` or `before`, and the same new text, `after`.

The native service keys pending saves, preparation and persistent lookups by repository, hash, both paths, view and whitespace mode. A versioned ID separates ambiguous older records. They are ignored until normal cache cleanup, so the first read of a previously cached diff rebuilds it. A bad entry affects only that comparison. Missing or mismatched line records invalidate a read. A transient read exception leaves sibling comparisons alone.

The in-memory source key also distinguishes the repository path, explicit comparison hash and parent index. Both views can still share source text. Saved reads reuse verified metadata paths and recheck the checkout before returning cached results or retaining freshly rendered text. These checks add filesystem and saved-index reads. They do not start another Git process.

## Windows Debug measurements

The warm fixture issues 4,096 requests with a synchronously completed in-memory cache stub. It measures calling-thread managed allocations and elapsed time in the service. It excludes BLite, saved-worktree verification and the WebView.

| Cache hit implementation | Bytes per call | Total time for 4,096 calls |
| --- | ---: | ---: |
| Original, focused | 1,544 | 6.74 ms |
| Typed key and a semaphore on every lookup, focused | 704 | 12.23 ms |
| Typed key with locking only on misses, focused | 624 | 4.59 / 2.18 ms |
| Typed key with locking only on misses, full runs | 624 | 2.28 / 1.82 ms |

The first attempt reduced allocations but serialized hits unnecessarily. The final version checks pending saves and looks up the persistent entry before taking a build semaphore. After an uncontended miss, the old code performed a second database read. The new code checks pending results and a completed-save counter. It only repeats the persistent lookup if a write could have overtaken the miss.

The existing 5,000-line benchmark changes every twentieth line and seeds 1,500 unrelated refs. Two complete runs on `68fca16b` measured 19.1 / 20.0 ms to open, 7.5 / 8.4 ms to switch to combined and 0.2 ms to repeat. With this change those measured 24.3 / 22.9 ms, 10.1 / 8.9 ms and 0.1 ms. Process-wide open allocations were 7,391,408 / 7,324,656 bytes before and 7,949,984 / 7,948,480 after. Cold open and switching were slower in these samples. The isolated warm-hit result does not describe the cost of constructing the first diff.

## Diff row allocations

**Construct diff rows with their final highlight lists** follows `12a362bf`.

The old row initializer created six empty lists before object initializers replaced up to six of them. The renderer and BLite mapper now pass their final lists into an internal constructor. The public parameterless constructor and the six mutable list properties remain available. Every unused list still belongs to a single row and column.

Generating both views of a 512-line file with a single changed line allocated 477,216 bytes in both baseline runs. With the new constructor the same fixture allocated 395,200 bytes. The 82,016-byte reduction matches 2,563 avoided list allocations on this runtime. This test measures only synchronous row construction and comparison on the calling thread. The paired-view tests also compare serialized output with separate renders. A cache restoration test uses distinct syntax scopes and change types across all six properties.

On the same 5,000-line fixture, the two full runs now measured 17.6 / 22.9 ms to open, 8.2 / 9.1 ms to switch and 0.2 / 0.1 ms to repeat. Process-wide allocation on open was 7,308,624 / 6,349,048 bytes. Timing and process-wide counts vary with runtime work and buffer reuse. The 512-line fixture provides the more repeatable allocation comparison.

Both 2,261-case runs passed in 56.2 / 57.3 seconds inside VSTest and 65.8 / 65.3 seconds overall. The complete gate still exceeds one minute.

## Reconnects and unreadable objects

**Recover missing Git objects and share commit reads until checkout changes** follows `dbaf8de1`.

In `CommitFileDiffRecovery.test.tsx`, opening A, B and A again before either native reply arrived issued three bridge requests before the change and two afterward. Both viewers of A now share the same read. B can finish late without replacing A. Reopening a completed comparison still costs zero additional bridge calls. This measures command counts with deferred replies, not elapsed desktop time.

The frontend keeps one promise per distinct pending comparison or detail read until settlement, bridge timeout or checkout invalidation. The completed caches retain their existing size limits. The bridge still finishes its own work after a viewer closes. Switching checkouts discards pending and completed entries for the affected tab. The next selection pays for a fresh read. An invalidated reply cannot replace a newer request with the same key.

The desktop fixture added eight files to a disposable repository. Moving the eighth loose object out of the object database previously produced a cacheable binary result for a text file. Missing blobs now cause a retryable error in diffs and patch generation. Details recover the changed paths from the same tree comparison without reading the blobs again. This repeats path matching on failure. Neither cache retains partial totals. No Git process is needed for this fallback. Cache schema 10 rebuilds the transient database once so previously misclassified entries cannot survive an upgrade.

With the same 5,000-line fixture as the row constructor measurements above, the two full runs measured 17.0 / 22.0 ms to open, 7.4 / 8.9 ms to switch and 0.1 / 0.1 ms to repeat. Open allocated 7,308,496 / 7,308,944 bytes process-wide. Managed allocation on the isolated warm lookup stayed at 624 bytes per call. These samples do not establish a cold-open speedup.

Both 2,265-test runs passed. VSTest took 58.1 / 56.0 seconds. The complete gate took 69.1 / 66.2 seconds, still over the one-minute goal.
