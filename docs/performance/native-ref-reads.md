# Native reference reads

## HEAD and packed refs

**Resolve the selected HEAD once and seek sorted packed refs** follows `e212395f`. Graph startup now derives the branch name and commit lookup key from one bounded read of the selected worktree’s HEAD. The graph uses its existing reference dictionary. Staged status, remote sync and branch comparison use the targeted reader. A loose ref takes precedence over the packed copy, including when the loose ref is unreadable as an object ID.

`NativeHeadLookupPerformanceTests` seeds 100,000 branch names through `PackedRefFixture` in a disposable Windows checkout. After a warmup, the test resolves HEAD near the end of the packed file and then looks for a missing branch. It excludes fixture construction and all graph rendering.

| Windows Debug sample | Two lookups | Managed allocation |
| --- | ---: | ---: |
| StreamReader, one string per line | 67.96 ms | 47,136,760 bytes |
| Seek by UTF-8 ref name | 1.15 ms | 9,024 bytes |

- Only files declaring the `sorted` capability use binary search. Each probe skips the initial partial row and peeled tag records. Unsorted files and probes without a complete record use sequential scanning within the remaining range.
- Each lookup rents a 16 KiB byte buffer, enlarged if needed to hold the requested ref name, hash and delimiters. Unrelated long lines can span multiple reads. There is no persistent file mapping or ref index. The gate caps allocation and avoids a single-run latency threshold.
- A separate parity test uses Git to pack a disposable checkout with 1,501 refs and compares samples across heads, remotes and tags against `git show-ref`. Other fixtures exercise SHA-1 and SHA-256, split records, non-ASCII names, cancellation, missing and malformed input, and linked checkouts. No Git subprocess is needed for production lookups.
