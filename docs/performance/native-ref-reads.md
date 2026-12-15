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
