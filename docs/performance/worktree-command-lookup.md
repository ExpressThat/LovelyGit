# Looking up a single worktree

Recorded in **Protect worktree commands and read metadata only for the selected checkout**, following `a7dd229a`.

Selecting one linked checkout used to build and sort the whole worktree list before finding the requested row. Open, Reveal, Terminal, Lock, Unlock and Remove now use a targeted native lookup. Creation uses the same lookup to check whether the destination is already registered. The sidebar still loads all rows.

## Measurements

`WorktreeLookupPerformanceTests` creates a disposable primary checkout with 200 linked registrations on disk, including 67 lock files. It selects checkout 87, checks its lock reason and compares the complete record from both readers. Both readers warm up before measurement. Each entry below is the total for **four** lookups in one local Windows Debug run.

| Backend run | Build full list and select | Read selected checkout | Full list bytes allocated | Selected checkout bytes allocated |
| --- | ---: | ---: | ---: | ---: |
| 1 | 62.0 ms | 24.5 ms | 1,295,656 | 636,456 |
| 2 | 63.1 ms | 25.6 ms | 1,295,656 | 636,456 |

The selected checkout took about 60% less time and allocated 51% fewer managed bytes in this fixture. The stopwatch covers native lookup only. It excludes saved-tab checks, Git execution, UI updates and the extra verification around mutations. The isolated test compares process-wide allocated bytes and reports elapsed time without a machine-specific time limit.

## Costs and safeguards

- A linked checkout still requires scanning every registration's backlink to detect duplicates. The reader uses the same concurrency limit of 32 and skips unrelated HEAD and lock reads, row construction and sorting. It retains no cache between requests.
- The source and destination are reserved during creation. The database gate is released before running Git or hooks. Rechecking directory identity, local branch availability and the new checkout's pointers adds filesystem reads. A disconnected saved path stays reserved for its original repository.
- Git still handles each mutation with one invocation. Creation keeps the existing `checkout.workers=8` setting. The native checks cannot make filesystem changes by external processes atomic with Git. If verification fails after creation, the new files stay on disk for inspection.

Run `scripts/Test-LovelyGitSessionHealth.ps1` followed by `scripts/Invoke-LovelyGitTestGate.ps1` twice. Look for `WorktreeLookupPerformanceTests` in each TRX under `artifacts/tests`.
