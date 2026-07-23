# Commit Details: Dense Collections And Resizing

## Scope

This iteration stayed inside historical commit details. The disposable
`artifacts/general-ui-performance` fixture supplied a 5,000-file commit with
601 exact references. No repository mutation was performed.

The real WebView2 app was exercised at 700×560, 900×720, 1250×800, and
1440×900 physical pixels with 125% Windows display scaling. The checks covered
the initial details layout, expanded and filtered references, deep file-list
scrolling, keyboard resizing, pointer resizing, hover, and focus.

## Dense Collection Results

- The 5,000-file list retained its bounded virtual window and reached the
  final `group-049/file-04999.txt` row.
- The collapsed reference preview mounted only its summary. Expanding 601 refs
  retained a bounded virtual window.
- Filtering after scrolling to the final reference reset the new result safely
  and rendered the exact `perf/branch-042` match.
- Compact layouts kept the first changed files visible. The 1250-pixel native
  window supplied a 986 CSS-pixel near-breakpoint check, while 1440 pixels
  supplied the desktop side-panel layout.

No collection code needed changing; preserving its existing virtualization
was the lowest-resource result.

## Splitter Finding And Decision

The details splitter had a narrow rem-scaled hit area. Its outer panel clipped
the half that extended into the workspace, including half of the horizontal
resize icon. Hover or keyboard focus also promoted the entire workspace-height
divider to the primary color, making it resemble an accidental line through
the interface.

- The hit target is now an explicit 32 CSS pixels, independent of application
  font size.
- The panel clips its inner content rather than the outer splitter, preserving
  the full target and icon without allowing commit content to overflow.
- Hover and focus reveal the compact horizontal-resize grip. Focus uses a
  local ring; the full-height divider remains the normal border color.
- The handle advertises Left and Right Arrow shortcuts and its tooltip
  explains precise keyboard resizing.
- Handled arrow keys prevent default browser scrolling. Unrelated keys remain
  untouched.
- Pointer dragging and keyboard resizing both persist the resulting width.

## Evidence

- `artifacts/commit-details-dense-final-700.png`
- `artifacts/commit-details-dense-final-900.png`
- `artifacts/commit-details-dense-final-1250.png`
- `artifacts/commit-details-dense-resizer-hover-final-1440.png`
- `artifacts/commit-details-resizer-element-final.png`
- `artifacts/commit-details-dense-filter-700.png`
- `artifacts/commit-details-dense-files-final-700.png`
- `artifacts/commit-details-dense-resizer-final-1440.json`

Every final native journey passed the page-error and error-console gates.

## Performance

The changed splitter adds no listeners, observers, timers, or repeated work.
The root bundle moved from 725.40 kB / 232.16 kB gzip to 725.60 kB /
232.25 kB gzip. CSS moved from 109.66 kB / 17.98 kB gzip to 110.38 kB /
18.05 kB gzip. Dense files and refs retain their original bounded virtual
windows.
