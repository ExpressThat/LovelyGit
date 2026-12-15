# Whole-file selection and Git input

Commit `Protect file staging across checkout and directory changes and batch Git path input` follows `721ce414`.

## Benchmarks

Windows development machine. These are service-level observations from disposable fixtures. The timings exclude Git startup, filesystem watchers and desktop rendering.

| Workflow | Before | After |
| --- | --- | --- |
| Encode 20,000 selected paths into a counting memory stream | 40,000 writes, 4.35 ms | 17 writes, 1.09–1.12 ms |
| Check three paths spread across 100,000 version 2 index entries | No directory check | 21.4–21.9 ms, 4,144 bytes |
| Materialize the entire index on the same fixture for comparison | Reference measurement | 47.9–48.5 ms, 8,802,176–8,802,320 bytes |

The first row compares a focused baseline run with two full Debug runs. All 548,890 bytes, including the NUL separators and UTF-8 filenames, were identical. The number of writes measures calls to the destination stream. It does not measure OS writes or predict end-to-end speedup.

## Trade-offs

- Git receives literal paths via standard input. A pooled 32 KiB buffer replaces two writes per file. One path requests a buffer sized for its encoding, and an oversized path can grow the batch. Stage, unstage, selected stash and tracked discard share this writer.
- Before staging or unstaging selected files, LovelyGit scans the native index once with sorted UTF-8 directory prefixes. A literal pathspec still matches descendants, so checking only the file on disk misses staged deletions and directories that have disappeared. The scan adds latency, but does not allocate a record for each unrelated file.
- Required Git index extensions, including split and sparse indexes, trigger a streaming `git ls-files --stage -z` read. Unstaging also checks the current commit tree, visiting only selected parent directories. Staging checks the working files and recognizes tracked submodules. Explicit whole-checkout actions skip selection validation.
- The saved checkout is checked before and after Git. The index check compares length, time and the stored checksum. External processes can still change the checkout between the last check and Git taking its own lock. A warning after Git means the user should inspect the original checkout before retrying.

Run `scripts/Test-LovelyGitSessionHealth.ps1`, then `scripts/Invoke-LovelyGitTestGate.ps1`. The TRX output includes `GitPathspecPerformanceTests` and `GitIndexPathReaderPerformanceTests`. The tests check the exact bytes, bound the number of writes and compare allocations with a full read without relying on a single timing sample.
