# Commit Details Selection Failure

## Scope

This audit covers loading and failure behavior when the selected historical
commit changes. Merge-parent refresh behavior remains separate because it
intentionally keeps the current commit visible.

## Defect

When a newly selected commit failed to load, Commit Details retained the
previous commit's metadata, statistics, references, and files. The graph
highlighted the new row while the panel described another hash. Its alert also
called this a refresh, making the mismatch look authoritative.

The native reproduction selected `Rewrite half of large source` while the
panel continued to show `Rewrite 5000 files` and its 5,000-file statistics.

## Decision

Loaded state now records both the repository and requested commit identity:

- only another request for the same repository and commit may retain visible
  details as a refresh fallback;
- selecting another commit or repository starts that identity's own announced
  loading state;
- failure for a new identity displays the initial `Couldn't load commit
  details` alert without stale metadata;
- parent switching and same-commit refresh still preserve valid content;
- Retry continues to request the selected identity and moves focus to its
  heading only after success.

## Verification

CMG changed the selected commit's native request to an invalid object ID inside
the disposable `artifacts/general-ui-performance` repository.

- Before desktop mismatch:
  `artifacts/commit-details-cross-commit-failure-before-1440.png`
- Final desktop failure:
  `artifacts/commit-details-cross-commit-failure-final-1440.png`
- Final desktop retry:
  `artifacts/commit-details-cross-commit-retry-final-1440.png`
- Final compact failure:
  `artifacts/commit-details-cross-commit-failure-final-700.png`

At 1440x900 and 700x560, the failure contained only the selected commit's
error state. After restoring the request, Retry loaded the correct heading and
moved keyboard focus to it. Page-error and error-console gates were clean.

Automated coverage exercises both commit changes and repository changes,
asserting that neither exposes the prior loaded response while the next
request is pending or after it fails.

## Performance

The loaded state retains two existing request strings. Each transition adds
two constant-time identity comparisons and no request, render subtree, timer,
listener, observer, collection pass, or cache. The production root bundle
changed by approximately 0.15 kB raw and 0.03 kB gzip.
