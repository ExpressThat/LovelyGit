# Clone and Remote Transport Optimizations

- Reused immutable real-Git seeds for remote checkout, patch generation/application, sparse checkout, and repository operations; replaced assertion-only remote/head/config Git processes with direct state reads. The remote suite falls from 16.79 to 10.28 seconds under full contention while retaining production Git mutations and exact repository-state assertions (current test-gate checkpoint).
- Grouped repository seed templates under one PID/start-time-owned testhost root and taught the official gate to reclaim inactive roots after the child exits. A one-time cleanup removed 10,623 abandoned template roots; complete gates now leave zero, while per-test repositories remain exclusive short-path copies and inherited read-only attributes are normalized once (current test-gate checkpoint).
- Reconciled a successfully initialized repository directly into the frontend's known-repository state instead of issuing a redundant full-list request before opening it. Warm WebView2 dialog completion falls from 237.9 to 225.2 ms and the initial commit appears in 251.0 ms instead of 259.2 ms, while direct Git's required init and empty commit consume a 221.1 ms median (current initialization checkpoint).
- Virtualized remote-management rows and disabled per-row layout motion above 20 remotes, preserving small-list entrance motion without animating every row during large-list scrolling (`8847a07`).
- Compressed large remote-list responses before the native bridge while retaining the direct small-list response path. A 10,000-remote manager that previously timed out beyond 12 seconds now opens in 108.6 ms, reaches the final remote, and retains only eight rows / 994 DOM nodes with clean diagnostics (current maximum-remote checkpoint).
- Streamed remote-list configuration through the shared pooled span reader, eliminating temporary strings for ignored refspec and section lines. A 10,001-remote native read falls from 18.02 ms / 8.92 MB allocated to 12.00 ms / 3.89 MB. Compact responses also normalize omitted null push URLs in place, turning a formerly rejected valid 10,000-remote payload into a 60.9 ms cold desktop open with 18.37 MB observed heap / 850 nodes; add/remove retain 3.8-4.2 ms feedback and remain Git-config-bound (current remote-list hydration checkpoint).
- Verified a full public-network clone reports separate monotonic overall and current-phase progress through enumeration, counting, compression, receive, delta resolution, checkout, and completion; the 20,693-object fixture opened in 4.91 seconds.
- Verified active cancellation against an 824,255-object public remote reaches the canceling state in 6.2 seconds without freezing the WebView. The journey exposed a locked temporary pack that survived the old one-shot cleanup.
- Retry partial-clone cleanup after Git releases locked files, remove read-only files when required, and surface a specific error if the destination still cannot be reclaimed. The folder-name field now handles direct WebView input consistently with the URL and destination fields (`d795e85`).
- Audited clone, Fetch, Pull, and Push against an exclusive local bare remote with 5,000 files and successive 64 MiB incompressible blobs. Clone opened in 4.53 s, Fetch presented in 988.5 ms, and warmed Push settled in 1.35-1.37 s with 2.2-3.5 ms disabled feedback; direct Git took roughly 5.0 s, 1.20 s, and 1.45-1.66 s respectively (current remote-transfer checkpoint).
- Verified clone cancellation settles in 91.6 ms without leaving a partial destination or Git process, and added a disposable HTTP Basic challenge proving Git credential helpers still supply authentication while terminal prompts remain disabled (current remote-transfer checkpoint).
- Suppressed unused successful Pull output and raised only Pull's bounded parallel checkout from four to eight workers. A rotated direct median falls from 1,921.9 to 1,436.3 ms and the compiled desktop from 6,337.4 to 5,673.1 ms; twelve workers and the Windows wrapper were rejected for poor speed/memory trade-offs (current pull-parallelism checkpoint).
- Suppressed stale remote-status failures after leaving a repository and made missing-repository status lookup explicitly nullable. The real desktop now reaches New Tab with clean page-error and error-console gates even when the superseded request rejects; direct data/resolver and frontend stale-request regressions are covered. Two final backend gates pass all 976 tests in 50.37 and 49.63 seconds (current remote-transfer checkpoint).
- Suppressed redundant successful `git push --delete` output for remote-branch deletion while preserving stderr failure diagnostics. Alternating local-bare-remote samples improved from 191.0 to 184.2 ms average; the compiled desktop paints protected feedback in 36.1 ms, succeeds in 263.7 ms, and removes the authoritative ref in 313.7 ms without changing local state (current remote-delete checkpoint).

## Verify transfer destinations

**Reject missing remotes before Git can interpret their names as folders** follows `3b2c8c9f`.

Ten Windows regression cases used a private checkout, a bare remote and a different bare repository in a subfolder named `origin`. After renaming the configured remote, the old commands pushed branches and tags into the subfolder, deleted refs from it or wrote `FETCH_HEAD`. The failures also affected implicit push and pull with a stale branch remote. The new checks reject those requests before starting the transfer. Tests inspect refs, HEAD, the index, local edits and the absence of a fetch result.

For an explicitly named remote, a pooled native scan can verify a straightforward local URL. Default selection, included settings and ambiguous syntax use one read-only Git configuration process. Git then performs the transfer under its original remote name and handles refspecs, push URLs and authentication. The fallback holds Git's configuration output and a temporary map for the duration of verification. It does not put configuration output in the user-facing error or a persistent cache.

The service checks the saved checkout twice and compares SHA-256 digests of the common and per-worktree config files across that check. A same-size URL change with a restored timestamp stops the operation. This is a preflight check. It cannot lock out other clients after the last read, or detect every concurrent edit of an external include or global config.

### Named remote cost

`VerifyNamedDestinationDoesNotBuildAListOfUnrelatedRemotes` checks the last of 10,000 added remotes plus origin. It uses a stable test checkout resolver and rejects any attempt to start a config process. The measurement includes the two digest passes, parsing and path comparison. It excludes database access, the desktop bridge and the transfer. The earlier commands performed no destination check.

| Windows Debug | Time per check | Allocated bytes |
| --- | ---: | ---: |
| Stream hashing, focused 1 | 21.00 ms | 68,088 |
| Stream hashing, focused 2 | 24.70 ms | 79,008 |
| Pooled 64 KiB reads, focused 1 | 10.17 ms | 187,104 |
| Pooled 64 KiB reads, focused 2 | 9.88 ms | 134,008 |
| Pooled reads, full suite 1 | 9.17 ms | 67,960 |
| Pooled reads, full suite 2 | 9.56 ms | 68,144 |

Large files now use incremental hashing with a cleared 64 KiB rental. Small files keep the stream implementation. Pool availability affects process-wide allocations. The gate caps the warmed check at 250,000 bytes. Reading all remote models in the two full runs allocated about 3.86 MB. The full 1,818-test gates took 63.89 and 59.99 seconds.
