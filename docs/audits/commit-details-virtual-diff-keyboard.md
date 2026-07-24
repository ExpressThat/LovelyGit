# Commit Details Large Diff Keyboard Navigation

## Scope

This audit stayed inside the historical Commit Details file diff. It used the
disposable `artifacts/general-ui-performance` repository's 100,000-line added
file and exercised the real WebView2 app at 1440 by 900, 900 by 720, and 700
by 720.

## Findings

The large-file renderer kept only a small virtual window mounted, but its
1,800,018-pixel scroll viewport had a tab index of `-1`, no accessible name,
and no direct keyboard scrolling. Keyboard users could not reach most of a
100,000-line diff.

Native End-key verification also exposed a phantom line 100001. A final line
terminator was incorrectly counted as a separate empty source line.

## Resolution

- The virtual viewport is a named, focusable region with Arrow, Page, Home,
  and End keyboard scrolling.
- Modified shortcuts are left untouched and scrolling is clamped to the
  viewport boundaries.
- The existing virtualizer, diff colors, line numbers, wrapping, horizontal
  range control, and display toolbar remain unchanged.
- Frontend line count is derived from the decoded text, so an old cached
  payload cannot retain the phantom trailing row.
- Backend string and byte payload paths share a span-based line counter.
  A terminal LF ends the final real line instead of creating another one.
- The large-diff threshold uses the same line-count contract as its payload.

## Native Verification

At all three sizes, Page Down moved the focused viewport and End reached the
real final line 100000. The final viewport measured 1,800,000 pixels rather
than 1,800,018. It retained 40 rows at 1440 by 900 and 33 rows at both compact
sizes; the last mounted virtual index was 99999.

The narrow layouts retained the source line number and semantic added color.
The viewport accessibility snapshot exposes the keyboard-navigation region.
Every journey passed page-error and error-console gates.

Evidence:

- `artifacts/commit-details-virtual-diff-keyboard-before-1440.png`
- `artifacts/commit-details-virtual-diff-keyboard-after-1440.png`
- `artifacts/commit-details-virtual-diff-keyboard-after-1440-a11y.json`
- `artifacts/commit-details-virtual-diff-keyboard-after-900.png`
- `artifacts/commit-details-virtual-diff-keyboard-after-700.png`
- `artifacts/commit-details-virtual-diff-keyboard-after-700-a11y.json`

No user repository was opened or modified.

## Performance

Virtualization remains bounded and the keyboard behavior adds no component
state, observer, timer, or persistent listener. The frontend already scans
decoded text to build line offsets; excluding a terminal LF is an O(1) check.
Backend string and byte counting use `ReadOnlySpan<T>` without temporary
arrays or strings.

The production root bundle remained 734.54 kB / 234.95 kB gzip. The lazy
diff-content chunk changed from 40.35 kB / 12.46 kB gzip to 41.20 kB / 12.78
kB gzip.
