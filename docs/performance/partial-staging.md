# Partial staging

Commit **Validate partial staging against current Git content and protect the index during commits**, based on `d6b819ea`.

## Behavior

A selected line's position in the working file can differ from its destination in the index. The previous zero-context patch staged a second insertion one line too low after skipping the first insertion. Reversing a later deletion had the same problem. A stale hunk could also introduce text that was no longer in the file.

LovelyGit now reads the relevant index entry, the indexed blob and either the working file or HEAD. It matches each selected side against the native line comparison. In the combined layout the two halves of a replacement can be selected independently. An unrecognized row, duplicate selection or stale line ending cancels the entire selection. Other edits can remain outside the selection.

Git still owns the index write. A single UTF-8 patch includes the indexed content as context and changed lines. It handles missing final newlines, additions and deletions. For untracked files, Git checks ignore rules first. A successful untracked edit uses two Git processes as before, with one index write. A rejected untracked selection needs no temporary intent entry or compensating removal.

The command reservation prevents conflicting LovelyGit commits, remote operations, staging, tab removal and worktree removal at the same saved path. Partial staging verifies the saved checkout again after patch preparation. The filesystem and external Git commands are independent. In particular, a working file can change after the last read.

## Measurements

Run `scripts/Invoke-LovelyGitCiTests.ps1 -Suite Performance` on a healthy session. `PartialStagePerformanceTests.PrepareLineFromLargeDiff` selects line 19,000 in a 20,000-line LF file. It measures selection validation, construction and UTF-8 encoding after one warmup, excluding file I/O, object lookup, Git execution and UI rendering.

| Windows fixture | First validated implementation, Debug bytes | Final Debug bytes | Final Release bytes | Release time | Final patch bytes |
| --- | ---: | ---: | ---: | ---: | ---: |
| One tracked modification | 6,887,032 | 3,386,600 | 3,386,600 | 1.69 ms | 388,997 |
| One untracked insertion | 2,110,608 | 1,168 | 1,168 | 0.42 ms | 95 |

The comparison starts with the first correct implementation during development. The old zero-context implementation omitted the verification work and could produce different results. The numbers are local samples. Only allocation is gated.

- The first implementation encoded complete before and after copies through a large string builder and an intermediate string. Writing one sized UTF-8 array and sharing unchanged leading and trailing context reduced the tracked patch from 777,871 to 388,997 bytes. The tracked Debug sample rose from 4.24 to 4.68 ms. Prioritize correctness and bounded allocations over drawing timing conclusions from these individual runs.
- Single-sided changes scan the original text without materializing a line model. When only selected rows are needed, scanning stops after the last match.
- Work still scales with the size of a tracked file. Full-context patches cost more than isolated zero-context edits. Real Git tests verify the resulting index blobs, preservation of working files and rejection of a competing index edit.
