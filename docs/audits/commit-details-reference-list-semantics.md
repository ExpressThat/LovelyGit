# Commit Details reference-list semantics audit

## Scope

This iteration stayed inside the expanded References collection in historical
Commit Details. It reviewed the existing 601-reference native WebView2
accessibility snapshots at compact and desktop sizes, then verified the
virtualized list implementation and its frontend regression coverage.

## Finding

The collection rendered semantic `<ul>` and `<li>` elements, but Tailwind's
`list-none` styling caused WebView2 to suppress their implicit accessibility
roles. Existing native snapshots exposed the named keyboard-navigation region
and each branch/tag pill, while the `All references` container and every
virtual row were generic nodes. Assistive technology therefore received no
list or list-item relationship for the bounded collection.

## Decision

- The existing `<ul>` now declares `role="list"`.
- Every mounted virtual `<li>` declares `role="listitem"`.
- The `All references` accessible name remains on the list.
- Existing `aria-posinset` and `aria-setsize` metadata still describes each
  mounted row's position in the complete collection.
- The separately named keyboard region remains the focus and scroll surface.
- Virtualization, row height, overscan, filtering, and keyboard handling are
  unchanged.

## Native verification

The real WebView2 app was checked at 520×720, 700×720, 900×720, and
1440×900 physical pixels using a disposable repository with 601 refs. Every
size exposed one named list and fourteen mounted list items while retaining
the bounded virtual window. At 520 pixels, End scrolled past 16,000 pixels and
remounted the final `perf-299` tag with intact list-item semantics and focus.

All native assertions passed, the screenshots were visually inspected, and
the final page-error and error-console gates were clean. The fixture was
removed from LovelyGit and disk afterward.

Evidence:

- `artifacts/commit-details-reference-list-semantics-520.png`
- `artifacts/commit-details-reference-list-semantics-520-end.png`
- `artifacts/commit-details-reference-list-semantics-700.png`
- `artifacts/commit-details-reference-list-semantics-900.png`
- `artifacts/commit-details-reference-list-semantics-1440.png`
- `artifacts/commit-details-refs-expanded-900-final-a11y.json`
- `artifacts/commit-details-refs-keyboard-after-700-a11y.json`
- `artifacts/commit-details-refs-keyboard-after-1440-a11y.json`

The focused frontend test also asserts the explicit roles alongside the
10,000-item virtual set size, keyboard navigation, filtering, and empty state.

## Performance

This change adds static accessibility metadata to existing DOM nodes. It adds
no elements, state, effects, listeners, observers, measurements, or mounted
rows, so reference filtering, scrolling, and virtualization costs are
unchanged. The production root bundle moved from 740.06 kB / 236.95 kB gzip
to 740.09 kB / 236.94 kB gzip; CSS remained 110.89 kB / 18.19 kB gzip.
