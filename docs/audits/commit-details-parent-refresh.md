# Commit Details Parent Refresh

## Scope

This audit covers merge-parent switching inside Commit Details only. It does not
cover branch comparison, the commit graph, or working changes.

## Defect

Commit Details kept the last successful files and statistics visible while a
new merge parent loaded. The parent selector instead followed the requested
parent immediately. If the request failed, the panel could therefore claim to
show Parent 2 while its content still belonged to Parent 1.

## Resolution

The loaded commit-details state now records the parent index that produced the
visible response. The selector follows that loaded identity rather than the
new request:

- while another parent loads, the previous parent remains selected;
- after a failure, the previous parent remains selected beside the retained
  content and retry alert;
- after a successful response, the content and selected parent advance
  together;
- cached responses carry their own comparison parent index.

## Automated Coverage

`useCommitDetails.test.tsx` verifies the loaded parent identity for initial
loads, cache hits, in-flight refreshes, failures, and successful retries.

`CommitDetails.test.tsx` verifies that a failed request for Parent 2 does not
mark Parent 2 as selected while Parent 1 content remains visible.

## Native WebView2 Verification

A disposable twelve-parent merge repository was exercised through CMG at
700x560 and 1440x900. The next native request was deliberately changed to an
invalid parent index at the messaging boundary to produce a real backend error.

- Compact failure:
  `artifacts/commit-details-parent-refresh-failure-fixed-700.png`
- Compact retry success:
  `artifacts/commit-details-parent-refresh-retry-success-700.png`
- Wide failure:
  `artifacts/commit-details-parent-refresh-failure-fixed-1440.png`

At both sizes the last loaded parent remained pressed after failure. Restoring
the native request and choosing Retry moved focus back to the loaded heading
and selected the requested parent only after success. Page-error and
error-console gates were clean.

## Performance

The change adds one number to the existing loaded state and no new requests,
effects, DOM nodes, caches, or list passes. The refresh path retains the same
request count and rendering complexity.
