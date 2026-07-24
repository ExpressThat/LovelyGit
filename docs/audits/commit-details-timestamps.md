# Commit Details Timestamp Audit

## Scope

This pass stayed centered on historical Commit Details and its shared commit
date formatter. A disposable repository contained hand-authored commits at:

- one second before the Unix epoch;
- the Unix epoch;
- JavaScript's maximum supported date;
- the first unsupported second;
- the maximum signed 64-bit timestamp.

The real WebView2 app was inspected at 520x620, 700x700, 900x760, and
1440x900.

## Finding

Git permits timestamps beyond the range JavaScript can represent. Both the
graph and Commit Details previously passed those values directly to `Date`,
which exposed the literal text `Invalid Date`. That looked like a rendering
failure, gave assistive technology no explanation, and provided no canonical
machine-readable value for valid dates.

## Resolution

- Unsupported values now display the deliberate label `Invalid timestamp`.
- Commit Details exposes that state as a named note with a tooltip explaining
  that Git's timestamp is outside the supported date range.
- Valid values use a semantic `time` element with an ISO timestamp and retain
  the user's localized visible date.
- The exact canonical value is available in the native tooltip.
- The graph uses the same explicit invalid label for consistency.
- Pre-epoch and extreme valid dates retain their correct UTC identity.

## Evidence

- `artifacts/commit-details-timestamp-before-longmax-520.png`
- `artifacts/commit-details-timestamp-after-longmax-520.png`
- `artifacts/commit-details-timestamp-after-maxvalid-520.png`
- `artifacts/commit-details-timestamp-after-maxvalid-700.png`
- `artifacts/commit-details-timestamp-after-maxvalid-900.png`
- `artifacts/commit-details-timestamp-after-maxvalid-1440.png`
- matching accessibility snapshots under `artifacts/`

The smallest overlay and the wide side-panel layout had no document-level
horizontal overflow. All completed native runs passed the page-error and
error-console gates.

## Performance

The graph path still creates only the `Date` and localized label it already
needed; it does not allocate the canonical ISO string. Commit Details creates
one additional ISO string only while the selected commit is open. The change
adds no state, effects, requests, listeners, observers, timers, or list work.

Against the preceding production build, the root bundle increased by about
0.73 kB raw and 0.19 kB gzip. CSS, the icon sprite, and the Commit File Diff
lazy chunk did not increase.
