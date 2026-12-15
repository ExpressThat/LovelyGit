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
