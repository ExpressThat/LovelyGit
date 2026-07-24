# Commit Details changed-file semantics audit

## Scope

This iteration stayed inside Commit Details. A purpose-built disposable
repository supplied a three-file ordinary collection and a twelve-file
virtualized collection, including a long filename and a Unicode filename.

The real WebView2 app was checked at 700×720, 900×720, and 1440×900 physical
pixels. Accessibility-tree roles, row position metadata, keyboard navigation,
compact layout, desktop side-panel layout, and virtualization were inspected.

## Finding

Both changed-file variants rendered semantic `<ul>` and `<li>` elements, but
Tailwind's marker-removing `list-none` styling caused WebView2 to suppress their
implicit accessibility roles. Baseline native snapshots exposed zero lists and
zero list items. The virtual collection's separately named keyboard region
remained visible, but it did not communicate that its rows formed one list.

## Decision

- Ordinary and virtualized `<ul>` elements now declare `role="list"`.
- Every mounted `<li>` declares `role="listitem"`.
- Existing `aria-posinset` and `aria-setsize` metadata continues to describe
  each virtual row's position in the complete collection.
- The named virtual keyboard region remains the focus and navigation surface.
- Buttons keep their complete path, status, and line-total accessible names.
- No wrapper, row, measurement, observer, state, or event handler was added.

## Native verification

The ordinary fixture exposes one named list and three list items. The virtual
fixture exposes one named list, its keyboard-navigation region, and all twelve
mounted list items with a declared set size of twelve. End moves focus to the
Unicode final row while its closest ancestors remain `listitem` and `list`.

Visual evidence:

- `artifacts/commit-details-list-semantics-700-virtual.png`
- `artifacts/commit-details-list-semantics-900-ordinary.png`
- `artifacts/commit-details-list-semantics-900-virtual.png`
- `artifacts/commit-details-list-semantics-1440-virtual.png`

All native journeys passed page-error and error-console gates.

## Performance

This is static accessibility metadata on existing elements. The root bundle
changed from 740.01 kB / 236.92 kB gzip to 740.06 kB / 236.95 kB gzip. CSS
changed from 110.86 kB / 18.18 kB gzip to 110.89 kB / 18.19 kB gzip.
Virtualization behavior and mounted-row counts are unchanged.
