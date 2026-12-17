# Performance benchmarks

See how LovelyGit handles large histories and diffs, what the benchmarks measure and where disk speed, cache state and repository layout still matter.

## Open a large history

For a comparison of desktop timings, search and memory use, [explore the performance results](/performance).

LovelyGit reads Git objects and pack files with a native parser. The graph requests pages of rows and the interface renders the visible region. Opening a repository does not require mounting every commit as a row.

![Graph lanes and branch labels in the smaller Aurora demonstration project.](/screens/graph.png)

In a Windows Debug sample with **10,000 packed commits**, the native open took **11.6 ms**. Reading the first 128 rows took **29.5 ms**. Total measured allocation was 1,613,384 bytes. These figures describe backend operations and exclude the desktop startup and rendering time.

[Graph fixture, dependency ordering and measurements](https://github.com/ExpressThat/LovelyGit/blob/v0.1.0/docs/performance/graph-ordering.md)

## Switch large diff layouts

A Windows Release fixture used **20,000 lines**, 500 sets of branch, remote and tag references and an unstaged change. The benchmark warmed the combined view once, then alternated between the two layouts five times each.

- **Side by side** took 4.33 ms in total across five returns. The previous implementation took 94.06 ms.
- **Combined** took 5.03 ms in total across five returns. The previous implementation took 90.56 ms.
- Managed allocations across the ten switches fell from 81,247,856 to 3,763,320 bytes, a reduction of about **95%**. This is allocated memory over the test, not the app’s resident memory.

The samples exclude initial loading, message transport and WebView rendering. Reusing layout data saves work but retains a bounded payload. The working diff checks content to avoid reusing results after an edit. A changed file or whitespace option can require rebuilding.

[Large diff methodology and trade-offs](https://github.com/ExpressThat/LovelyGit/blob/v0.1.0/docs/performance/large-diff-views.md)

## Search and refresh

Commit search reads the repository directly. It can retain traversal state for 30 seconds to continue a partial search. Releasing pack readers between requests lets Windows move a folder while search is idle. A new scan may spend time reopening readers.

[Read the search measurements](https://github.com/ExpressThat/LovelyGit/blob/v0.1.0/docs/performance/commit-search-checkouts.md) and [working tree refresh tests](https://github.com/ExpressThat/LovelyGit/blob/v0.1.0/docs/performance/working-tree-pages.md).

## Reproduce or report a slowdown

The figures are local observations for specific fixtures. CPU, storage, antivirus scans, shared runners and warm caches all affect results. For the backend Release tests, use the [repository’s benchmark instructions](https://github.com/ExpressThat/LovelyGit/blob/v0.1.0/PERFORMANCE.md). Benchmark jobs run separately from coverage instrumentation.

When [reporting a slowdown](https://github.com/ExpressThat/LovelyGit/issues), include the app version, operating system, approximate commit and file counts, the exact action, and timings for first and repeated attempts. Remove private paths, URLs and commit messages from any examples.
