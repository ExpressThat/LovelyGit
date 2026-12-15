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
