# Commit Details Reference Keyboard Navigation

## Scope

This audit stayed inside the expanded References collection in historical
Commit Details. It used 601 local branches and tags attached to a commit in
the disposable `artifacts/general-ui-performance` repository. The real
WebView2 app was exercised at 1440 by 900 and 700 by 560.

## Finding

The expanded collection retained a bounded virtual window, but its 16,834
pixel scroll viewport had a tab index of `-1`, no accessible name, and only 14
reference pills mounted. Filtering could locate a known ref, but keyboard
users could not directly scroll and inspect the unfiltered collection.

## Resolution

- The viewport is a named `All references keyboard navigation` region.
- Arrow keys move one 28-pixel row, Page keys move one visible viewport, and
  Home and End reach the collection boundaries.
- Scroll positions are clamped, and modifier-key combinations remain
  untouched.
- The focus treatment uses the existing semantic ring and border tokens.
- Filtering after a deep scroll resets safely to the matching result.

Automated coverage verifies the landmark, tab stop, advertised shortcuts,
line/page movement, end clamping, Home reset, modifier pass-through, bounded
virtualization, filtering, and the empty-filter result.

## Native Verification

At both sizes, Page Down moved one 250-pixel viewport and End reached offset
16,584. The final mounted window contained only 14 pills, from `perf-486`
through `perf-499`, and focus remained on the navigation region.

Filtering for `perf/branch-042` after the deep scroll reset the collection to
offset zero and mounted exactly one accessible local-branch pill. Both final
journeys passed the page-error and error-console gates.

Evidence:

- `artifacts/commit-details-refs-keyboard-after-1440.png`
- `artifacts/commit-details-refs-keyboard-after-1440-a11y.json`
- `artifacts/commit-details-refs-keyboard-after-700.png`
- `artifacts/commit-details-refs-keyboard-after-700-a11y.json`
- `artifacts/commit-details-refs-filter-after-700.png`

No user repository was opened or modified.

## Performance

The existing virtualizer and 14-pill measured window are unchanged. The
shared key handler performs constant-time arithmetic only while the region is
focused; it adds no state, effects, observers, timers, or persistent
listeners. The production root bundle changed from 733.80 kB / 234.86 kB gzip
to 734.54 kB / 234.95 kB gzip. CSS size did not change.
