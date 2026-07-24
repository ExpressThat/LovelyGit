# Commit Details Structured Diff Keyboard Navigation

## Scope

This audit stayed inside Commit Details file diffs. It covered the ordinary
and compact-payload side-by-side and combined renderers used by historical
commits and Working Changes.

The disposable `artifacts/general-ui-performance` repository supplied a
100,000-line modified file with 50,000 additions and 50,000 deletions. The
real WebView2 app was exercised at 1440 by 900, 900 by 720, and 700 by 720.

## Finding

The structured diff renderers retained efficient virtual windows, but their
scrollports were unnamed `div` elements with a tab index of `-1`. Keyboard
users could operate a visible partial-staging button, but could not directly
scroll through a large historical or working-tree diff.

The side-by-side viewport measured 1,800,000 pixels for 100,000 rows. Combined
mode measured 2,700,000 pixels for 150,000 display rows. Both mounted only 40
rows at the wide size.

## Resolution

- Side-by-side, combined, and single-sided virtual-text diffs now share one
  keyboard viewport rather than maintaining separate scrolling behavior.
- Each renderer exposes a concise named region and advertises Arrow, Page,
  Home, and End shortcuts.
- Arrow keys move one visual source line, Page keys move one viewport, and
  Home and End clamp to the collection boundaries.
- Modified-key combinations and events originating from line or hunk action
  buttons remain untouched.
- The existing virtualizers, horizontal range controls, synchronized source
  scrolling, diff colors, line numbers, wrapping, and partial-staging actions
  remain unchanged.

## Native Verification

At 1440 by 900, End reached row 100,000 in side-by-side mode and the final
display row in the 150,000-row combined model. Both retained 40 mounted rows.

At 900 by 720, combined mode retained 33 rows and reached the final source
line. At 700 by 720, side-by-side mode did the same while preserving both
line-number gutters and add/remove colors. Every viewport remained focused
after navigation.

Accessibility snapshots expose `Combined file diff` and `Side-by-side file
diff` regions. All native journeys passed page-error and error-console gates.

Evidence:

- `artifacts/commit-details-structured-diff-keyboard-before-1440.png`
- `artifacts/commit-details-structured-diff-keyboard-before-combined-1440.png`
- `artifacts/commit-details-structured-diff-keyboard-after-side-by-side-1440.png`
- `artifacts/commit-details-structured-diff-keyboard-after-combined-1440.png`
- `artifacts/commit-details-structured-diff-keyboard-after-combined-1440-a11y.json`
- `artifacts/commit-details-structured-diff-keyboard-after-combined-900.png`
- `artifacts/commit-details-structured-diff-keyboard-after-side-by-side-700.png`
- `artifacts/commit-details-structured-diff-keyboard-after-side-by-side-700-a11y.json`

No user repository was opened or modified.

## Performance

The change adds no component state, observer, timer, listener, row, or
repository request. One event handler is attached to the already-mounted
viewport, and key handling is constant time. Virtualization remains bounded
at 33 to 40 mounted rows in the measured journeys.

The production root bundle changed from 734.54 kB / 234.95 kB gzip to 734.54
kB / 234.94 kB gzip. The lazy diff-content chunk changed from 41.20 kB /
12.78 kB gzip to 41.39 kB / 12.89 kB gzip.
