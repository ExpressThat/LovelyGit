# Large diff view switches

Measured on Windows on 2026-12-15. Baseline `a1acbefb`. Change recorded in the commit titled “Reuse large diff layouts and distinguish missing working files from binary content”.

## Reproduction

Run `scripts/Invoke-LovelyGitCiTests.ps1 -Suite Performance` after checking session health. Compare the `AlternatingLargeDiffViews` results in the Release TRX files under `artifacts/coverage/backend`.

Each disposable fixture contains a 20,000-line file and 500 sets of branch, remote and tag refs. The staged fixture includes 10,000 other files and packed objects. The test warms the combined view once and alternates layouts. Times are summed backend milliseconds per layout. Bytes are total managed allocations across both layouts. These samples exclude WebView rendering, IPC and initial load.

| Group | Pairs | Combined before → after (ms) | Side by side before → after (ms) | Allocated bytes before → after |
| --- | ---: | ---: | ---: | ---: |
| Unstaged | 5 | 90.56 → 5.03 | 94.06 → 4.33 | 81,247,856 → 3,763,320 |
| Staged | 3 | 56.05 → 8.54 | 59.07 → 8.07 | 42,141,576 → 620,344 |
| Untracked | 5 | 6.31 → 3.00 | 5.53 → 2.13 | 13,195,328 → 4,133,168 |

The new `LargeBinaryDiffOnlyNeedsTheHeader` probe opened an 8 MiB zero-filled untracked file after warmup. Debug allocated 16,781,648 bytes before and 12,248 bytes after. Release allocated 11,928 bytes after. Existing time limits remain in place. Allocation limits are 8 MB each for unstaged and untracked switches, 5 MB for staged switches and 1 MB for the binary probe.

## Trade-offs

- Each singleton can keep one rendered payload in memory. The 2 MiB budget covers path, compressed data and line ending overrides. Keys, object headers and small metadata are additional. The committed path shares the existing source bundle where available. No new persistence or Git processes are required.
- Only referenced tuple-v4 rows with their source bundle and compressed single-sided virtual text support both views. Each response owns its mutable lists. Explicit and tuple-v2 rows still build per view.
- Working diffs re-read both sides. For eligible input between 64,000 bytes and 16 MiB combined, SHA-256 fingerprints add CPU work to guard against stale content. Timestamp and size alone miss a same-length save with a preserved timestamp. Changing whitespace options, staging or switching paths can require rebuilding.
- Read text into one owned byte array. For working files at least 1 MiB, diff reads probe the first 8,000 bytes for NUL before allocating the full buffer. Status hashing still reads the entire file. Changes in file length during a read can require a retry. This does not guarantee an atomic snapshot during concurrent writes.
- The results are local samples. CPU, disk, runtime and runner contention affect elapsed time.
