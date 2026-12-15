# Checking the saved stash before a change

The commit **Check saved stash identities before applying or deleting work** follows `0b5dfc55`. Previously a stash action used a movable reflog position with no identity check. A newer stash could receive the requested change.

## Native lookup

Before Apply, Pop, Delete or Branch, compare the full commit ID from the selected row with the current record. The native reader walks backwards from the end of the shared stash log in 8 KiB blocks. It borrows one buffer and uses 4 KiB of stack scratch for headers that cross a block. It never builds the list of earlier messages. A missing, truncated or unrecognizable record stops the action. The time to check an older entry depends on the bytes between that entry and the end of the log.

| Local Debug, Windows, 100,000 stashes | Elapsed | Allocated |
| --- | ---: | ---: |
| Full native list, before the new guard | 99.05 ms | 27,579,280 B |
| Full native list, after | 101.21 ms | 27,579,816 B |
| New check of the second-newest entry | 3.44 ms | 9,400 B |

The previous mutation had no preflight cost. These samples show why a second full list read would be costly. The full list is still used for display. The guard adds no Git process. Run the official test gate with `--filter FullyQualifiedName~Stash` and inspect `GitStashReaderPerformanceTests` for the fixture, allocation limits and timings. Absolute timings vary with the host.

## Safety boundaries

The singleton command service rejects overlapping stash writes to the same common Git directory. It releases that entry after success, rejection, failure or cancellation. Apply uses the verified object ID. Pop, Branch and Delete retain Git's own reflog semantics. Another process can still race the interval between the preflight and Git's own mutation.

Real-Git tests seed two saved versions of the same file and try each action using the first hash at the newer slot. Before the fix all four actions changed repository state. They now preserve HEAD, index, files, stash ref and log. Reselecting the old stash at its current slot deletes just that commit.

## Complete backend runs

Two clean runs of the official gate with the overlapping-delete test passed 1,416 tests in 38.09 s and 38.25 s on this development machine. Two earlier runs on the preceding commit took about 65 s. The difference includes machine load and test scheduling, so it does not measure an application speedup. No timing or coverage limit changed.
