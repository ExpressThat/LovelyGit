# Saved commit detail reads

**Verify saved commit details before publication and share overlapping cache reads** follows `e9688b34`.

The desktop command verifies the saved worktree before cache access. A cached answer must match the requested hash and pass a fresh checkout check. A miss also rechecks the checkout before opening the object database. The native parser reuses the resolved metadata paths, skips the ref scan and verifies the checkout after building details, before queuing the result for persistence. Alternate-parent comparisons still bypass first-parent caching. Verification adds filesystem and saved-list reads. It does not reserve the worktree or start Git.

## Overlapping requests

First-parent lookups use the repository ID and hash directly as a dictionary key. Only an overlapping request allocates a shared completion task. Callers that wait for a result still validate their own saved checkout. Cancellation detaches an individual waiter. If the owner fails or is cancelled, waiters can start a new lookup with their own cancellation tokens. Completed reads leave the dictionary, and the separate queue for background saves remains bounded at eight entries.

An uncontended cold miss previously issued two cache reads. The regression tests now require one, including when the cache throws or returns another hash. Three simultaneous requests for the same commit, one cancelled, perform one lookup and one save. A different repository with the same hash proceeds independently.

## Windows Debug measurements

The repeated-read fixture opens the same initial commit 4,096 times with a synchronously completed cache response. It isolates the service layer from BLite deserialization and saved-folder verification. The test counts managed allocations on the calling thread, requires all responses to complete synchronously and checks that each returns the supplied detail object.

| Implementation | Bytes per hit | Total for 4,096 hits |
| --- | ---: | ---: |
| Original, focused run | 1,016 | 1.89 ms |
| Rejected semaphore per lookup, focused run | 648 | 6.77 ms |
| Shared task only on contention, focused run | 336 | 2.04 ms |
| Shared task only on contention, complete runs | 336 | 1.74 / 1.82 ms |

The allocation reduction is consistent. Timing differences at this scale are too small to claim an end-to-end speedup. Avoid creating a semaphore for every hit. It reduced allocations from the original but imposed work on the common uncontended path.

The existing 2,000-file interactive benchmark took 19.6 / 27.2 ms before and 24.7 / 24.9 ms after. Persistence finished at 99.7 / 94.6 ms before and 95.3 / 94.5 ms after. With 1,500 unrelated refs, the native service allocated 40,232 bytes before and 39,624 / 39,264 after. These benchmarks also use the direct path API and exclude saved-list validation.

The full 2,236-case suite took 57.0 / 56.6 seconds inside VSTest and 73.9 / 66.1 seconds including build and cleanup. The complete gate remains over the one-minute target.
