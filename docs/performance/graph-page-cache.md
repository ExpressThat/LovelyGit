# Deep history reads

Commit `Cache bounded commit-graph pages during deep history walks` follows `a000f89a`.

## What changed

Comparing two commits separated by 10,000 divergent commits used a small random read for each commit record and each parent ID. On Windows the first direct comparison in the Release performance suite reached 300.55 ms, just beyond the 300 ms limit. Four preceding runs took 271.58–287.42 ms with little margin for slower hosts.

The native reader still reads the graph header, chunk table and fanout directly. After 64 record reads it starts keeping 8 KiB pages in pooled arrays. A reader shares up to 256 pages (2 MiB) across its open graph layers. A record that straddles a page boundary and a miss after the budget is exhausted use direct reads. Pages belong to the original file handles and are returned when the reader fails or is disposed. The cache has no process-wide repository keys.

## Local Release results

The fixture has two branches of 5,000 commits each, one common parent and 1,500 unrelated refs for the direct comparison. The native reader still returns all 5,000 ahead and 5,000 behind. The timings below are from the performance suite on the same Windows development machine.

| Operation | Before | After |
| --- | --- | --- |
| Full comparison by commit IDs | 300.55 ms | 164.62–179.53 ms |
| Count history only | 176.12 ms | 51.60–61.33 ms |
| Full comparison by branch name on the divergent fixture | 197.87 ms | 75.15–85.13 ms |

The two full Debug runs also improved from 191.14–192.76 ms before caching to 88.48–91.31 ms afterwards for direct comparisons. The first cached Release direct comparison allocated 10,831,296 bytes compared with 10,248,024 before. Additional page buffers explain the trade-off. The 16 MB allocation and 300 ms time limits remain unchanged. Large graphs with scattered reads can exhaust the budget, so these results do not establish the same speedup at every repository size.

## Reproduction

Run `scripts/Invoke-LovelyGitCiTests.ps1 -Suite Performance` and inspect the `NativeBranchComparisonPerformanceTests` entries in the Release TRX. The full test gate also walks 512 additional commits across a split graph and checks every parent directly against fast-import results. Cache tests cover layer isolation, page boundaries, short reads, the memory limit and disposal.
