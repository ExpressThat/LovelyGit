# Reviewing a bisect candidate

Measured in the commit **Verify bisect candidates and recover unavailable sessions**, based on `f67b7e45`. Windows, .NET 10, Debug, isolated performance collection. Run the normal backend gate with `--filter FullyQualifiedName~GitBisect` and inspect the TRX output.

## Native read

The reader parses the worktree's bisect log and computes a review ID in one pass. A new Git process is only needed for the requested mutation. The UI sends the review ID back so a changed candidate or changed log invalidates the previous choice, even when the file timestamp is unchanged. This check cannot exclude a concurrent external Git process between validation and execution.

| Fixture | Before | After |
| --- | --- | --- |
| One log with 10,000 possible candidates, a quoted result and an unterminated trailing line | 28.81 ms, 2,670,856 B | 15.69 ms, 227,464 B |
| Five refreshes with 1,500 unrelated refs | 19.36 ms, 227,224 B | 19.00 ms, 237,648 B |

These single local samples compare the initial timestamp-based review with the final content check. The long-log test enforces a 700,000-byte allocation ceiling. Timings vary with process and filesystem load.

The pooled reader borrows 4,096 characters and parses spans. Lines crossing a buffer boundary can still require temporary storage. Incremental SHA-256 adds work per line and a small cost for short sessions. The bounded frontend cache retains one review ID per active entry. There is no retained copy of the log.

## Full gate

Both runs passed 1,390 tests. VSTest took 57.21 and 57.52 seconds. The wrappers took 65.03 and 65.09 seconds including build and cleanup. Both exceeded the one-minute development target. The slowest cases were LFS tracking and submodule state at roughly four seconds each, compared with 2.5–2.8 seconds in the earlier 1,381-test runs. Keep monitoring the complete gate on slower hardware.

## Exact-byte session checks

Recorded in **Protect bisect operations across checkout changes and stream exact review bytes**, following `87db9655`. The same Windows Debug tests ran in the isolated performance collection. The table compares the two preceding full backend runs with two runs after the change. Each pair gives elapsed milliseconds and process-wide allocated bytes for the whole operation.

| Fixture | Before run 1 | Before run 2 | After run 1 | After run 2 |
| --- | ---: | ---: | ---: | ---: |
| 10,000 log lines and confirmed result | 13.63 ms / 251,520 B | 30.35 ms / 251,352 B | 7.00 ms / 55,208 B | 6.30 ms / 55,376 B |
| Five reads with 1,500 unrelated refs | 17.98 ms / 184,824 B | 18.43 ms / 184,992 B | 19.78 ms / 101,064 B | 20.56 ms / 100,896 B |
| Start with 1,500 unrelated refs | 157.75 ms / 272,216 B | 155.15 ms / 272,160 B | 155.08 ms / 258,656 B | 149.83 ms / 259,928 B |

A separate focused run of the 10,000-line fixture moved from 15.46 ms / 217,232 B to 7.68 ms / 22,688 B. Pool warmth and disk load affect these samples. The new 4 MiB single-line fixture allocated 22,064 B in each full run. Editing a byte in the middle changed the review ID and left the detected result intact.

The reader hashes the original bytes in 32 KiB pooled blocks. It retains at most 96 bytes of a split line on the stack for result parsing. This removes per-line hash updates and avoids buffering long subjects. File boundaries, missing markers, branch identity, skip refs and bisect controls now participate in the review. Sorting the local bisect ref names and checking additional files costs about 2 ms across five short reads here. No process or cache stays alive for the reader.

Start checks the branch and target again after resolving the known-good object. Good, Bad and Skip pass an explicit reviewed commit to Git. Saved-checkout reservations cover all mutations. Reads can still refresh during another edit. External processes can still change the files between verification and Git taking its own locks.

The two 2,000-test runs passed. VSTest took 63.57 and 61.22 seconds, with 79.72 and 70.56 seconds including build and cleanup. This exceeds the one-minute development target. The serialized Git shell collection took 36.55 and 34.42 seconds. Its longest individual cases were submodule deinitialization and reinitialization (6.41 and 5.94 seconds) and LFS tracking (5.86 and 5.00 seconds).
