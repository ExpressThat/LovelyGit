# Saving tab order

**Commit the saved repository, path and tab order together** follows `56795643`.

Adding or forgetting a tab used to commit the saved repository and path index before saving its position. A failure writing the order could leave a tab added or removed even though LovelyGit reported an error. Both paths now write all three records in the same BLite transaction, with one commit and one order lookup. Duplicate occurrences of a removed ID are discarded together. No Git process or extra cache is needed.

## Local measurements

Windows Debug with a temporary, isolated `KnownRepositoryFixture` and one existing tab. Each batch performed 25 pairs of `RegisterAsync` and `RemoveAsync` for the same empty directory, creating a fresh ID each time. The fixture and initial tab were created before measurement. A temporary xUnit probe in the exclusive performance collection used a stopwatch and process-wide `GC.GetTotalAllocatedBytes(true)` deltas. The baseline had the order writer extracted so both versions could use the same failure injection.

| Batch | Two commits per operation | One commit per operation |
| --- | ---: | ---: |
| First | 32.6 ms / 5,939,440 B | 25.1 ms / 4,990,104 B |
| Warm 1 | 31.4 ms / 5,686,800 B | 24.8 ms / 4,672,464 B |
| Warm 2 | 32.7 ms / 5,683,520 B | 23.8 ms / 4,678,024 B |

These numbers cover saved-list storage only. Opening a real checkout also involves Git metadata, repository watchers and rendering. The transaction now spans the order write as well as the path and tab writes. Both versions serialize register and remove operations.

`RepositoryOrderTransactionTests` interrupts the real order writer after the insert or update and before commit. It checks the list, stored order and path index before and after reopening the database, then retries. The cases cover the first registration, a subsequent registration and removal of a missing folder. They verify exception rollback, without simulating power loss.
