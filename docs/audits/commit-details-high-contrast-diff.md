# Commit Details high-contrast diff audit

## Scope

This iteration stayed inside the historical Commit Details file diff. A
purpose-built disposable repository supplied unchanged context, a deletion, an
insertion, and a modified line with syntax and character-level highlighting.

The real WebView2 app was checked at 700×720, 900×720, and 1440×900 physical
pixels. Side-by-side and combined layouts were exercised with forced colors,
increased contrast, reduced motion, and light and dark color-scheme media.

## Finding

Combined diffs already exposed `-` and `+` in a dedicated marker column.
Side-by-side diffs identified changes through their Before/After panes, line
numbers, and translucent red/green fills, but had no explicit per-line
non-color cue. If a high-contrast implementation suppresses those fills,
modified rows become unnecessarily difficult to scan.

## Decision

- Side-by-side deleted and inserted cells now show `-` and `+` inside their
  existing four-rem line-number gutters.
- The marker and number remain together at every tested width; no column,
  horizontal range, or code space was added.
- Screen-reader-only text announces `Deleted line` and `Inserted line` before
  the corresponding number. The decorative visible marker is hidden from
  assistive technology to avoid duplicate punctuation.
- Unchanged context receives no marker or announcement.
- Existing red/green diff fills, syntax colors, character highlights, virtual
  rows, synchronized scrolling, and combined layout are unchanged.

## Native evidence

- `artifacts/commit-details-high-contrast-700-side-by-side-after.png`
- `artifacts/commit-details-high-contrast-900-side-by-side-after.png`
- `artifacts/commit-details-high-contrast-1440-side-by-side-after.png`
- `artifacts/commit-details-high-contrast-1440-dark-after.png`
- `artifacts/commit-details-high-contrast-700-combined-after.png`
- `artifacts/commit-details-high-contrast-1440-combined-after.png`

Accessibility snapshots expose two deleted and two inserted line announcements
for the modified fixture. All native journeys passed page-error and
error-console gates.

## Performance

The change adds static markup only to already-mounted changed rows. It adds no
state, effects, listeners, observers, timers, requests, or extra virtual rows.
The root and CSS bundles remain 740.01 kB / 236.92 kB gzip and 110.86 kB /
18.18 kB gzip. The lazy diff chunk changed from 42.91 kB / 13.19 kB gzip to
43.36 kB / 13.36 kB gzip.
