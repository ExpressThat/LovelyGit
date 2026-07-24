# Commit Details Long-Conflict Layout Audit

## Scope

This iteration stayed inside Commit Details and its conflict-resolution
drill-in. A disposable merge fixture supplied:

- a conflict at line 500 for four-digit gutter and virtualization coverage;
- a second conflict with 1,400-, 1,600-, and 1,800-character unbroken base,
  Current, and Incoming candidates;
- marker-free output containing an unresolved long base candidate.

The real WebView2 app was checked at 520x560, 700x560, 900x720, and
1440x900.

## Finding

The source panes passed:

- dynamically measured gutters preserved their line numbers;
- wrapping retained the existing red/green diff meaning;
- no-wrap mode provided independent horizontal scrolling for both sources;
- at 900 px the Current and Incoming scroll ranges reached 11,978 px and
  13,442 px without document-level overflow;
- vertical source synchronization and virtual rendering remained stable;
- the splitter remained reachable by keyboard.

The editable output also preserved its gutter, no-wrap behavior, and exact
selected candidate. At 520 px a 1,630-character Current candidate produced a
14,201 px output scroll range inside a 348 px editor.

The editable-result status strip failed at the compact width. Its fixed 28 px
height allowed the title, explanatory copy, and status badge to wrap over one
another.

## Decision

- Keep the status strip at its compact single-row height.
- Make `Editable result` and the resolution badge non-wrapping, stable items.
- Give the explanatory copy only the remaining width and truncate it there.
- Preserve the complete explanation in a title so pointer users can still
  inspect it.
- Do not add observers, breakpoints, or viewport state for this local layout
  problem.

## Native Verification

After the change:

- 520 px keeps the title, explanation, and badge on one collision-free row;
- 700 px shows the full explanation and retains both source scrollbars;
- 900 px provides a useful output editor while preserving both source panes;
- 1440 px keeps the resolver beside Working Changes without overflow;
- chunk selection produced the exact long Current output;
- page-error and error-console gates passed at every size.

Evidence:

- `artifacts/commit-details-long-unbroken-after-520.png`
- `artifacts/commit-details-long-unbroken-after-700.png`
- `artifacts/commit-details-long-unbroken-after-900.png`
- `artifacts/commit-details-long-unbroken-after-1440.png`
- `artifacts/commit-details-long-unbroken-output-nowrap-520.png`
- `artifacts/commit-details-long-unbroken-after-1440-a11y.json`

## Performance

The change adds no state, effects, observers, listeners, or measurements. It
only changes flex sizing in an already-rendered three-item strip. The root
bundle remains 734.54 kB / 234.94 kB gzip. The lazy conflict-resolution chunk
moves from 44.99 kB / 15.55 kB gzip to 45.23 kB / 15.58 kB gzip, including the
new regression test's associated source change.
