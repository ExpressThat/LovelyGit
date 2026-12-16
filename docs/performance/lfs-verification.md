# Git LFS checkout and pattern verification

**Keep Git LFS operations on the saved checkout and verify edits past the pattern limit** follows `7b419073`.

Git LFS still performs install, track, untrack, fetch, pull and prune. LovelyGit reserves the original checkout during the operation, verifies its identity before dispatch and rechecks it before and after loading the result. Status reads verify identity without reserving the checkout. The native reader reuses resolved paths. The extra verification costs filesystem and saved-index lookups, with no additional Git process.

The manager lists the first 10,000 distinct patterns. A successful Git exit used to be checked only against this list. After the limit, track and untrack now continue the same scan until the exact pattern is found or the file ends. Ordinary refreshes retain the original limit. Beyond the limit, plain patterns are compared as spans. Escaped patterns still need decoding. Split lines use the existing rented buffer, with a builder for oversized non-comment lines. A long comment can be skipped as it arrives.

## Windows Debug samples

The original baseline used two complete runs on `7b419073`. The late-pattern baseline was a focused run after enabling the extra scan, before changing the handling of comments and split lines. The original version reported the wrong result for that case. Final samples are from two complete runs. Measurements use elapsed time and process-wide managed allocation deltas in the isolated performance collection.

| Fixture | Baseline | Final |
| --- | ---: | ---: |
| 300,000 lines with 10,000 patterns | 43.44–45.99 ms / 1,870,496–1,903,800 B | 45.22–45.39 ms / 1,650,832–1,651,560 B |
| 10,000 patterns, a 4 MiB comment, 100,000 more patterns and a final quoted match | 72.49 ms / 18,474,488 B | 45.88–46.08 ms / 1,538,472–1,538,632 B |

The normal scan used less memory with similar latency. These measurements exclude Git execution and rendering. The real Git LFS integration retained install, track and untrack, using an isolated initialized checkout with no inherited template hooks. The two full runs passed 2,079 cases and took 64.54 and 63.90 seconds with build and cleanup. The one-minute target remains open.
