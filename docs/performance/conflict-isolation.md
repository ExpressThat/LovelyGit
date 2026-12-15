# Saving conflicts when a checkout changes

Commit `Isolate external merge tools and protect conflict saves when a checkout changes` follows `d174d0a9`.

## Local measurements

Two full Debug runs per version on the same Windows development machine. The tests count process-wide managed allocations around the operation. These samples include Git process launch for a manual save. External preflight uses a failing tool stub and excludes time spent editing.

| Scenario | Before | With checkout and index checks |
| --- | --- | --- |
| Save a 20,000-line manual resolution, 500 branches, 500 remote refs and 500 tags | 89.32–90.07 ms, 434,744–438,896 bytes | 111.71–116.45 ms, 452,912–453,536 bytes |
| Open a tool on a conflict with 1,500 unrelated branches and handle failure | 11.94–12.53 ms, 30,424–30,544 bytes | 13.75–14.18 ms, 41,832–42,192 bytes |

The first implementation with the extra checks took 112.08–119.59 ms and allocated 454,240–467,072 bytes for the manual save. Reading in pooled 64 KiB blocks for incremental SHA-256 keeps the extra passes bounded and reduces the number of reads. The timing ranges overlap, so these measurements do not establish a speedup. The safety checks add about 22–27 ms compared with the original save.

## Where the work goes

- LovelyGit checks the saved checkout identity, the selected index stages including modes, and the working file. It checks the original against its backup before staging and again before any rollback. This costs extra path and index reads even when nothing changed.
- An external tool uses one temporary index and a copy of just the selected working file. Git still supplies the configured tool, object database and staging semantics. Success adds a path-scoped Git staging process. Scanning the tool output for markers uses an 8,192-character buffer, even for a single long line.
- A failed tool no longer rewrites the entire live index. That approach lost independent staging and could recreate a disconnected folder. If publication fails after a successful edit, the recovery file costs disk space until the user removes it. A locked file can require keeping its temporary directory.
- The testhost now seeds a conflicted repository once with `RepositoryTemplate` and gives every test an exclusive copy. Previously seven fixture classes each repeated the same merge. The two full commands with 1,839 tests took 66.1 and 59.7 seconds including build and cleanup, compared with 66.3 and 60.9 seconds before sharing the seed. The command still exceeds the one-minute target on some runs.

To reproduce, run `scripts/Test-LovelyGitSessionHealth.ps1` followed by `scripts/Invoke-LovelyGitTestGate.ps1`. Inspect the TRX output for `LargeConflict_ManualSaveDoesNotLoadRepositoryRefs` and `OpenAsync_PreflightDoesNotScaleWithUnrelatedRefs`. The existing 200 ms and 100 ms budgets and allocation limits still apply.
