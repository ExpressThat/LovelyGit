# Backend collection scheduling and shared Git seeds

**Start the Git shell collection early and reuse clean repository seeds** follows `9fd4e988`.

The long Git shell collection was starting late enough to leave most workers idle. In eight earlier Windows TRX reports its first test started 1.3–19.3 seconds into VSTest. In the last of those reports, ordinary parallel work finished at 25.51 s and the shell collection continued until 52.16 s. The exclusive performance collection then ran until 70.37 s.

## Measurements

Each sample below used the official test gate after a clean session check. Times for individual collections are relative to VSTest start. The complete gate also includes the incremental solution build, launch, report and cleanup.

| Local Debug run | Tests | Shell start | Shell end | Isolated start | Complete gate |
| --- | ---: | ---: | ---: | ---: | ---: |
| Prior full run | 1,375 | 19.30 s | 52.16 s | 52.21 s | 79.33 s |
| Default order control 1 | 1,377 | 0.79 s | 26.74 s | 26.77 s | 41.28 s |
| Default order control 2 | 1,377 | 12.08 s | 41.65 s | 41.70 s | 65.43 s |
| Early start, original seeds | 1,377 | 0.75 s | 27.51 s | 27.53 s | 43.22 s |
| Early start and clean seeds 1 | 1,381 | 0.78 s | 24.35 s | 24.37 s | 38.91 s |
| Early start and clean seeds 2 | 1,381 | 0.74 s | 23.81 s | 23.82 s | 37.63 s |

The controls used the same assembly sources as the scheduling trial with the collection orderer registration removed. The default order can already select the shell collection early. The benefit of explicit ordering is avoiding a late start. Other phases varied considerably with the machine. The entire wall-time difference cannot be attributed to scheduling or projected onto slower runners.

## What changed

- xUnit still randomizes the other collections. The 57 Git shell tests remain sequential within their collection. All 167 globally isolated tests started after parallel work completed in both final reports. The worker limit, time budgets and allocation limits are unchanged.
- Shared seeds use Git's empty template option. The local Git installation had 14 sample hooks per default checkout. Each new copy avoids those files and any custom machine hooks. The integration seed writes its test identity directly and saves two configuration processes.
- A divergent remote fixture starts from an exclusive copy of the common seed and rewrites both remote URLs before committing or pushing. This avoids repeating fast-import and reset. Tests verify the original checkout and remote stay independent.
- The bisect tests read the actual indexed blob, symbolic HEAD and branch target directly. This saves three Git launches while retaining Git for the bisect workflow.
- The orderer has a small transient cost proportional to the number of test collections. There are no extra test hosts, retained production caches or new production allocations.
