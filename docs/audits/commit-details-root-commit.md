# Commit Details Root-Commit Audit

## Scope

This pass stayed within historical Commit Details and its file-diff drill-in.
The disposable repository contained a single root commit with:

- 48 newly added text files;
- nested, deliberately long, Unicode, and emoji paths;
- a long Unicode tag attached to the root commit;
- 96 total added lines and no comparison parent.

The real WebView2 app was inspected at 520x560, 700x560, 900x720, and
1440x900.

## Result

No production defect was found:

- a root commit does not display a phantom parent selector;
- every file is correctly described as added against the empty tree;
- totals remain exact at 48 files, 96 additions, and zero deletions;
- long paths truncate without displacing status or line totals;
- the long tag remains constrained within the Commit Details panel;
- the 48-file collection keeps its bounded virtual window and exposes its
  complete size and item positions to accessibility tools;
- keyboard End reaches and focuses file 48 without mounting the whole list;
- opening an added file renders the two real lines with the existing green
  diff styling, source line numbers, and display controls.

The existing root-comparison path and virtual-list tests already cover the
underlying contracts. This audit therefore required no production or test
change.

## Evidence

- `artifacts/commit-details-root-520.png`
- `artifacts/commit-details-root-added-diff-520.png`
- `artifacts/commit-details-root-700.png`
- `artifacts/commit-details-root-900.png`
- `artifacts/commit-details-root-1440.png`
- `artifacts/commit-details-root-keyboard-end-1440.png`
- matching accessibility snapshots under `artifacts/`

The file-diff drill-in and final layouts passed the page-error and
error-console gates.

## Performance

This audit adds no runtime code, bundle bytes, requests, effects, listeners,
observers, caches, or retained state. The dense root commit preserves the
existing bounded virtual list rather than rendering all 48 file rows.
