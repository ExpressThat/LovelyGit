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
