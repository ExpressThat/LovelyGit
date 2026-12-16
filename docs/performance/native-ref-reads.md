# Native reference reads

## HEAD and packed refs

**Resolve the selected HEAD once and seek sorted packed refs** (`77539bd4`) follows `e212395f`. Graph startup now derives the branch name and commit lookup key from one bounded read of the selected worktree’s HEAD. The graph uses its existing reference dictionary. Staged status, remote sync and branch comparison use the targeted reader. A loose ref takes precedence over the packed copy, including when the loose ref is unreadable as an object ID.

`NativeHeadLookupPerformanceTests` seeds 100,000 branch names through `PackedRefFixture` in a disposable Windows checkout. After a warmup, the test resolves HEAD near the end of the packed file and then looks for a missing branch. It excludes fixture construction and all graph rendering.

| Windows Debug sample | Two lookups | Managed allocation |
| --- | ---: | ---: |
| StreamReader, one string per line | 67.96 ms | 47,136,760 bytes |
| Seek by UTF-8 ref name | 1.15 ms | 9,024 bytes |

- Only files declaring the `sorted` capability use binary search. Each probe skips the initial partial row and peeled tag records. Unsorted files and probes without a complete record use sequential scanning within the remaining range.
- Each lookup rents a 16 KiB byte buffer, enlarged if needed to hold the requested ref name, hash and delimiters. Unrelated long lines can span multiple reads. There is no persistent file mapping or ref index. The gate caps allocation and avoids a single-run latency threshold.
- A separate parity test uses Git to pack a disposable checkout with 1,501 refs and compares samples across heads, remotes and tags against `git show-ref`. Other fixtures exercise SHA-1 and SHA-256, split records, non-ASCII names, cancellation, missing and malformed input, and linked checkouts. No Git subprocess is needed for production lookups.

## Stash labels and shared commit tips

**Stream stash targets and build shared commit labels in linear passes** follows `b1ae0786`. The graph reads object IDs from the stash log in 64 KiB blocks. The stash sidebar continues to parse timestamps and full messages. Existing checks for the identity of a selected stash are unchanged.

`GraphStashPerformanceTests` uses two disposable Windows fixtures. The shared-tip fixture opens the native graph repository and resolves starting commits with 2,400 extra branch names, the primary branch and 2,600 stash labels on a single commit. Stash messages have 1,152 ASCII characters each. All 5,001 labels must survive exactly once. The other fixture loads raw refs for one stash with a 2 MiB message. The samples exclude seeding, frontend rendering and network activity.

| Windows Debug measurement | Before | After |
| --- | ---: | ---: |
| Shared-tip open and starting commits | 203.03 ms | 15.84 ms |
| Shared-tip managed allocation | 10,702,168 bytes | 2,988,592 bytes |
| Single long message, managed allocation | 12,547,320 bytes | 74,880 bytes |

- The pooled buffer is returned on success, failure or cancellation. The temporary list holds one object ID per valid record for newest-first numbering. Its size scales with entry count. The parser carries at most one split hash between blocks. The graph still needs the final names and targets.
- The raw dictionary already supplies one entry per full ref name. Within each kind, removing a constant namespace prefix preserves uniqueness. Checking the list of labels on each insertion made a shared commit quadratic. The graph now appends each label once and uses two stable passes to put stash tips before ordinary branches. HEAD retains first position and duplicate tips are still visited once.
- Tests cover malformed entries, a writer holding the log open, an exclusive file lock followed by retry, split delimiters and hashes, SHA-256, tags, cancellation and ordered reporting of missing objects.

## Reference cache validation and resumed searches

**Validate cached refs and resumed searches against the selected checkout** (`06cad0a8`) follows `f7ec5698`. Equal file sizes and modification times previously allowed replaced refs to keep their old targets. Native opens now use the parsed loose names and IDs together with SHA-256 digests of the packed file and stash log. The parser computes those digests from the bytes it actually consumes. Search retains this signature plus the HEAD text from the same open. It resolves the saved checkout and common directory again before continuing. No repository I/O runs inside the search service lock.

`RefSnapshotPerformanceTests` makes five warm cache checks against a disposable checkout with 4,000 branches through `PackedRefFixture` and 500 loose tags. Each check must return the same dictionary. The other case reads one loose ref with 2 MiB of whitespace and a split hash.

| Windows Debug sample | Before | After |
| --- | ---: | ---: |
| Five warm checks | 370.80 ms | 46.48 ms |
| Warm check allocation, total | 1,340,440 bytes | 1,336,264 bytes |
| Padded ref allocation | 8,429,808 bytes | 3,552 bytes |

The first implementation allocated 1,832,960 bytes for five warm checks. Returning the parallel parse buffer to the pool, adding tag batches directly to the result list and avoiding a second file buffer brought allocation back near the original level. Two full gates measured 49.37 and 49.54 ms, with 1,316,104 and 1,276,584 bytes allocated.

- The four-repository and 10,000-ref admission limits remain unchanged. Validating a cache entry reads packed and stash bytes, so the cost scales with their size and storage speed. The warm fixture does not measure a network volume or a large stash history. A changed packed file can require another read to parse its new entries.
- Loose ref validation uses the existing 32-worker cap and at most the requested number of valid loose tags. Temporary lock files are ignored. A vanished file leaves the rest of the scan usable. Access errors still propagate, and a later retry can succeed.
- Rewinding a loose or packed branch between the initial and deep searches in a 66-commit fixture removed the obsolete match and scanned the remaining 65 commits. Separate cases cover repointed and disconnected worktrees, unavailable metadata, interrupted reads, cancellation and retry.

## Expanding a partial commit search

**Resume the dialog's deeper search without rescanning earlier commits** follows `06cad0a8`. The initial dialog request asks for 50 results. **Search deeper** asks for 100. The previous session matcher required the same limit for both requests. That discarded the partially scanned history even when the repository and every filter were unchanged.

`DeepCommitSearchPerformanceTests` uses an exclusive copy of the 66-commit fast-import fixture and 4,000 extra branches on its tip. An author filter matches all 66 commits. The initial response displays 50 of 64 matches. The measured second request returns all 66 in order, including the 14 that didn't fit in the initial response. The test covers native validation, traversal and result construction. It excludes rendering, seeding and the initial request.

| Windows Debug sample | Second request | Managed allocation |
| --- | ---: | ---: |
| Reopen repository at the larger limit | 29.60 ms | 1,346,512 bytes |
| Resume with retained candidate IDs | 8.67 ms | 138,288 bytes |

The quick scan keeps at most 100 object IDs and sort priorities. It constructs display results only for requested rows. Reading the next header must succeed before the scan removes that commit from its queue. Separate tests cover retrying a missing parent, changing scope, shrinking the limit and ordering 120 equal-date matches by hash. A changed repository or query still forces a fresh search.

## Incoming conflict branches

**Keep conflicts readable and rank incoming branches across loose and packed refs** follows `c4efe90e`.

A merge conflict stores the incoming object ID. Several branches may name that commit. The old lookup chose the first storage group with a match, so packing local branches could change the displayed source to a remote branch. The reader now ranks local branches before remotes, then uses ordinal name order across both stores. A loose override still wins for the same full ref. A temporary lock or malformed ref cannot supply a label.

The Windows Debug fixture `IncomingBranchLookupDoesNotMaterializeUnrelatedPackedRecords` reads 20,000 unrelated packed heads and one matching Unicode branch. After one warm-up, the old lookup took 33.79 ms and allocated 6,640,160 bytes. The focused final run took 3.12 ms and allocated 66,288 bytes. Counts are process-wide. The test enforces a 500,000-byte ceiling and checks the selected name.

The pooled line reader compares object IDs in place. It checks for a loose override only when a packed name would outrank the best match so far. Lines split between blocks can still allocate. A matching loose local now requires checking packed candidates too, but a local match skips loose remote enumeration. No new Git process or persistent index is involved.

An unreadable ref can leave the branch label unavailable. The conflict view retains the versions, hunks and incoming commit ID. A failed lookup bypasses the response cache, so a later read can recover the name at the cost of rebuilding the comparisons. Tests hold exclusive locks on loose and packed refs during a real merge conflict, release them and verify the recovered metadata and unchanged worktree, index and merge target.

In two complete runs the packed fixture measured 3.11 / 3.14 ms and 66,288 bytes each. The existing 20,000-line conflict with 1,500 loose refs took 40.82 / 42.93 ms for three label reads, compared with 42.29 / 41.94 ms before. Initial conflict reads took 75.37 / 71.44 ms and manual saves took 113.44 / 111.40 ms. These results show the improvement on packed refs. The loose-ref timing differences are small enough to be run-to-run variation.
