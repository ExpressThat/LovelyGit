# Performance Workflow Coverage

This is the concise audit map for LovelyGit's user-visible workflows. Use the detailed [verified results](verified-results.md) for measurements and the [optimization inventory](optimization-inventory.md) for shipped changes and rejected experiments. Update this map when a workflow gains stronger evidence or a new gap is discovered.

Status meanings:

- **Verified**: representative large-scale backend and/or real WebView2 evidence exists.
- **Audited**: measured and already inside budget; the current implementation was deliberately retained.
- **Improve**: measured, but a material gap remains visible.
- **Partial**: important paths are covered, with a named variant still unverified.
- **Open**: no adequate end-to-end evidence yet.

| Workflow | Status | Current evidence | Remaining gap |
| --- | --- | --- | --- |
| Empty and active startup | Verified | Fresh data plus packed 5,001-commit package pairs, FCP, heap, host memory, and eager overlay/module audit | Repeat on a genuinely slower storage tier |
| Repository onboarding and New Tab | Verified | 1,000-record lists, initialization, clone, stale-ID recovery | Native folder-picker latency is OS-owned |
| Repository tabs and switching | Verified | 20 repositories, 60 activations, overflow scrolling, disposal and heap/handle checks | None currently identified |
| Idle open-repository resource use | Audited | Two quiescent 30-second compiled-desktop samples on a real 20,000-file worktree: 0-15.62 ms whole-tree CPU, no native messages or host handle growth, a 6.50 MB page heap, and 183.76 MB unique resident private working set across all seven processes (38.38 MB host) | The current runtime already trims to 179.55 MB when minimized and wakes within two frames; no safe active-window reduction remains identified |
| Native request/response bridge and diagnostics | Verified | The real untraced bridge completes an empty repository-list request in 0.30 ms median / 0.90 ms p95; traced operation now completes in 0.40/0.60 ms versus the former 15.90/20.90 ms observer-distorted path | None currently identified |
| Commit graph load, paging, and scrolling | Verified | Chromium random scroll plus 50,000-commit cold/deep/warm traversal | None currently identified |
| Graph refs, sidebar refs, and branch selectors | Verified | 10,601 refs, 10,102 branches, grouped hover, filtering, virtual scrolling | None currently identified |
| Panel, accordion, and graph-column resizing | Audited | 240-event/4 ms streams on the 5,001-commit / 465-change desktop | None; batching was rejected because frames remain inside budget |
| Commit details and changed-file lists | Verified | 2,000 files, ref-heavy reads, lifecycle and closed-panel retention | None currently identified |
| Commit and working-tree diff modes | Verified | 100,000-line files; Combined, Side-by-Side, Full file, Changes, wrap, whitespace; compiled close/reopen heap and private-working-set audit; idle native-response reclamation | None currently identified |
| Branch and commit comparison | Verified | 2,001 changed files plus a 100,000-line file, complete transport and diff opening | None currently identified |
| Search, reflog, file history, and blame | Verified | 50,000-100,000-commit traversals, bounded allocation, virtual lists, cancellation and retry; exact block-backed search state retains 9.25 MB less after 100,000 Chromium commits and cold opening no longer consumes the scan budget | Native deep search still trails direct `git log --grep` by design |
| Working Changes hydration | Verified | 20,001 ordinary files plus a 500,857-path missing-index Chromium fixture; background refresh is count-only, explicit status is disk-backed and paged, arbitrary first/final pages take 2.41-7.1 ms after indexing, and host/full-tree private memory is 51.92/372.67 MB instead of about 1.19/1.814 GB | None currently identified |
| Stage, unstage, discard, ignore, line, and hunk actions | Verified | 20,001 files, 100,000 CRLF lines, optimistic paint and exact index/worktree state | None currently identified |
| Commit, amend, and undo | Verified | 2,001-file commits with 100,000-line edits, Git/process memory and reconciliation | Git automatic maintenance remains variable |
| Patch copy, save, series, archive, and Apply Patch | Partial | Multi-megabyte patches, 1,001-file apply, 20,001-file archive core; pre-cancellation stops before object reads or prompting | Native save/open picker timing requires native-dialog automation |
| Conflict resolution and external merge tools | Verified | 20,002 files, 100,000-line conflict, all display modes, resolve/continue, preflight | External tool runtime itself depends on the configured tool |
| Branch, tag, checkout, reset, cherry-pick, revert, merge, and rebase | Improve | Maximum-ref and 1,001-file operations with exact state, failure and retry | Large checkout/Pull-style worktree transitions remain slower in-app than direct Git |
| Interactive rebase | Verified | Maximum 100-step plan plus 1,001-file conflict pause, abort and recovery | Git conflict checkout time remains variable |
| Stash create, inspect, apply, pop, drop, and branch | Verified | 500 stashes, 2,000-file inspection, and 1,001-file apply/pop/drop/branch with a 100,000-line file | Maximum branch audit includes immediate busy paint, stale-target failure/retry, exact Git state, Trace2 attribution, and clean desktop diagnostics |
| Clone, Fetch, Pull, Push, and authentication | Improve | 64 MiB transfers, progress, cancellation, credential-helper challenge, ref reconciliation | Pull is 8-10.5% faster in-app but its Git-owned checkout phase remains slower than direct execution |
| Remotes and upstream management | Verified | 10,001 remotes/refs, bounded rendering, targeted reconciliation and failures | None currently identified |
| Worktrees | Verified | 201 worktrees, create/lock/unlock/remove, virtual list and refresh costs | Native destination-picker latency is OS-owned |
| Git LFS, sparse checkout, submodules, and bisect | Verified | Maximum manager lists, large mutations, failures, cancellation and exact state; the 100,000-pattern sparse read completes in 7.00-8.17 ms under full-suite pressure / 16.51-18.43 ms focused, and its compiled dialog renders in 1,419.2-1,427.1 ms | Keep memory/speed worker trade-offs bounded |
| Settings, themes, fonts, and notifications | Verified | Startup split, 98 themes, bulk persistence, ten compiled lifecycle cycles and bounded notifications | None currently identified |
| Terminal, remote website, and reveal-in-file-manager handoffs | Partial | All responses are bounded at 100 ms with immediate failure/retry, validation-before-launch, and process-wrapper disposal | Measure actual native window/browser/file-manager readiness and operating-system child lifetime |
| Cross-client comparison | Open | LovelyGit has repeatable internal fixtures and ledgers; no competing desktop Git clients are installed on the current host | Run identical cold/warm workloads once comparable clients are available on the same hardware |
| Frontend/backend verification throughput | Verified | Complete gates and process-safety wrappers; the current remote-command lane falls from 15.82 to 12.14 seconds by reusing an exact pre-diverged root, and all 1,114 tests retain exact Git-state coverage in two official 44.59-46.83-second wrappers | Keep the gate below one minute as coverage expands |
