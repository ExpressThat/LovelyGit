# Commit Details: Working Tree Pagination

## Scope

This iteration stayed inside Commit Details and exercised the Working Changes
panel with both collections populated at once. A disposable repository under
`artifacts/commit-details-paging-audit` contained 600 staged and 600 unstaged
tracked modifications. Deliberately long Unicode paths pressured truncation,
row actions, and the compact section headers.

The real WebView2 app was checked at 700×560, 900×720, and 1440×900 physical
pixels. Each run loaded the first 250-file page in both independent lists and
then advanced the unstaged list with keyboard focus.

## Findings And Changes

The two list headers remained compact and readable at every tested size.
Long paths truncate within their rows, row actions remain visible, the lists
scroll independently, and the staged commit composer stays reachable.

The visual layout did reveal two related keyboard and screen-reader defects:

- The staged and unstaged pagers exposed four unrelated icon buttons without a
  named navigation region.
- Loading the next page temporarily disabled the focused button, causing
  WebView2 to move keyboard focus to the document body. The changed range was
  also silent because it was plain text.

Each pager is now a distinctly named navigation region. Its visible range is a
polite atomic status, and loading uses `aria-busy` plus guarded
`aria-disabled` controls so repeated activation remains blocked without
discarding focus. Native disabled behavior is retained at the actual first and
last boundaries. Focus-visible rings make keyboard position clear without
adding permanent chrome.

## Evidence

- `artifacts/commit-details-paging-after-700x560.png`
- `artifacts/commit-details-paging-after-700x560-next.png`
- `artifacts/commit-details-paging-after-900x720.png`
- `artifacts/commit-details-paging-after-900x720-next.png`
- `artifacts/commit-details-paging-after-1440x900.png`
- `artifacts/commit-details-paging-after-1440x900-next.png`
- Matching accessibility snapshots use the same names with a `.json` suffix.

All three native journeys proved that focus remained on `Next file page`, each
section exposed exactly one live range status, and page-error and error-console
gates stayed clean.

## Performance

Paging remains backend-driven at 250 files per collection, and the virtualized
lists keep only visible rows mounted. The change adds no effects, observers,
timers, polling, or per-row work. The root bundle remained 740.26 kB and moved
from 236.99 kB to 237.00 kB gzip. The lazy Working Changes bundle moved from
55.62 kB / 18.04 kB gzip to 56.62 kB / 18.30 kB gzip.
