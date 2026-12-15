# Commit graph ordering and paging

The change titled **Keep known children ahead of their parents during graph paging** follows `6cb6a643`. The native reader previously sorted equally dated branches by hash alone. A merge could appear below a parent and lose the line connecting them. A repository with a skewed clock could show its initial commit ahead of a four-parent merge.

The reader now counts direct children among competing commits it has already read. When a parent reaches the front of the queue early, the reader holds it until the last known child has been visited. Independent candidates retain the normal time, stash and hash ordering. A partial read is discarded after failure so retrying the cursor reconstructs its lanes.

A linear walk allocates neither tracking dictionary. Branching histories pay for the parent counts and any deferred queue entries, with capacity determined by the busiest frontier. The reader keeps using parsed parent IDs without adding Git subprocesses or fetching extra objects. This protects known edges. A more distant descendant hidden behind an unread commit with a skewed timestamp can still be discovered too late. Reading the entire history up front to obtain a complete topological sort would sacrifice bounded startup work.

## Local measurements

`CommitGraphPerformanceTests` loads the first 128 rows of 10,000 packed commits. The two focused runs below used the same filter and default Debug configuration. Single samples show the cost of the operation on this machine and cannot establish a speed improvement.

| Revision | Open | First page | Total allocated |
| --- | ---: | ---: | ---: |
| `6cb6a643` with the regression test | 14.8 ms | 34.9 ms | 1,622,912 B |
| With dependency tracking | 11.6 ms | 29.5 ms | 1,613,384 B |

`CommitGraphAncestryOrderTests` pages through a four-parent merge one row at a time with and without branch refs. It compares the replayed hash, row index and lane after reopening. The cancellation case previously returned only three of the four remaining commits on retry.

## History recovery and viewport demand

**Resume interrupted commit history and bound refreshes to the visible range** follows `02722968`. The graph now stops on a missing reply or a page that cannot advance. A failed request previously retried automatically when the viewport requested the range again. The regression fixture in `useCommitGraphRecovery.test.tsx` observed three requests instead of two after an interrupted second page. The updated loader makes two and waits for an explicit retry or refresh. Repeated activation while a retry is pending sends no extra requests.

The loader reads 128 rows at a time and prefetches 32 rows beyond the visible range. A test visits rows 500–520, returns to rows 0–30, then refreshes. Keeping the furthest requested row during recovery issued five requests after refresh. Using the latest visible end issued one. This is a request count measured with the frontend fixture. It does not estimate elapsed time on a particular drive.

Normal continuation pages still append to the existing array. On refresh the last good rows remain visible while the first replacement page is validated. A successful refresh starts a new array and ref index so tails and branch tips from the old snapshot can be reclaimed. The two snapshots can coexist until React commits the update. No additional Git process or persistent cache is involved.

## Missing objects and shallow boundaries

**Keep incomplete histories readable and isolate native object caches** follows `428126d5`. The object cache still has one process-wide limit of 4,096 entries and 8 MiB of payloads. Keys now include the primary object directory. Each cached value carries a snapshot token so the graph checks commit availability again after reopening or clearing the store. Previously a cached commit from a healthy repository could appear in another checkout where its object was missing. All three read paths reproduced this using paired disposable repositories.

Commit details can still reuse immutable commit bytes read by the graph in the same database. Trees and blobs remain reusable across diff views for that database. A trial restricting every cached object to one snapshot raised staged and unstaged view-switch allocations to 47,520,240 and 94,271,392 bytes respectively. Restoring same-database reuse brought those figures to 42,910,264 and 81,311,208 bytes on the Release fixtures. A cache miss invalidates the loose-object index at the next cache clear, so a restored object can be found without rescanning on every lookup.

The graph keeps the first unreadable ID per traversal. It reads shallow boundaries once at traversal start, retaining one ID per boundary and avoiding unnecessary parent reads. The 10,000-commit packed fixture returned its first 128 rows in 27.1 ms with 1,583,616 allocated bytes before changing traversal. The two full Debug runs took 10.7 ms and 11.9 ms with 1,604,072 bytes each. The earlier sample was a focused Debug run, so the timings do not establish a speedup. The Release run took 35.5 ms with 1,391,392 bytes. No Git process is introduced on the native read path.
