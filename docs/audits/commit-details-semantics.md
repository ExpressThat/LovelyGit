# Commit Details Semantic Summary

## Scope

This final component pass covers the accessible meaning of historical commit
references, summary statistics, and changed-file rows. It preserves the
existing compact visual design and collection virtualization.

## Findings

- Reference pills exposed only their text. A screen reader could not
  distinguish a local branch, remote branch, and tag with the same name.
- Changed-file buttons used their path tooltip as the accessible name. This
  replaced descendant text, omitting status, binary state, additions, and
  deletions.
- Visual file totals were announced as unexplained `+8` and `-3` fragments.
- Large file and line counts were displayed without digit grouping.
- The three summary cards were generic containers rather than a semantic
  description list.

## Decisions

- Treat each non-interactive reference pill as one labelled semantic image:
  `Local branch: main`, `Remote branch: origin/main`, or `Tag: v1`.
- Give each changed-file trigger an explicit name containing its complete
  display path, human-readable status, optional binary state, and exact line
  totals when available.
- Give visual add/remove figures screen-reader text using `additions` and
  `deletions` rather than relying on plus/minus pronunciation.
- Apply locale grouping to file totals and line totals.
- Represent the commit summary as a labelled `dl` with `dt` and `dd` pairs.

The full path remains in the tooltip, diff colors remain unchanged, and no
extra visible labels compete with the compact rows.

## Verification

The disposable `artifacts/general-ui-performance` repository supplied 5,000
files, 601 references, deferred totals, and an exact 50,000-addition /
50,000-deletion file.

- Dense desktop:
  `artifacts/commit-details-semantic-final-1440.png`
- Dense desktop accessibility:
  `artifacts/commit-details-semantic-final-1440-a11y.json`
- Exact-stat desktop:
  `artifacts/commit-details-semantic-stats-final-1440.png`
- Exact-stat desktop accessibility:
  `artifacts/commit-details-semantic-stats-final-1440-a11y.json`
- Exact-stat compact:
  `artifacts/commit-details-semantic-stats-final-700.png`
- Exact-stat compact accessibility:
  `artifacts/commit-details-semantic-stats-final-700-a11y.json`

The native snapshots expose `Local branch: ...`, a labelled commit-change
summary, and `large-source.txt, Modified, 50,000 additions, 50,000 deletions`.
Both sizes passed page-error and error-console gates.

## Performance

The change adds no requests, effects, listeners, observers, timers, caches, or
new row components. Number and label formatting runs only for the already
bounded visible virtual window or an ordinary list of at most ten rows. The
root bundle changed by approximately 0.85 kB raw and 0.31 kB gzip.
