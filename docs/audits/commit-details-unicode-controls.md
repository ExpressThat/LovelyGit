# Commit Details Unicode-Control Audit

## Scope

This pass stayed within historical Commit Details, its file-diff drill-in, and
the changed-file context menu. A disposable repository used valid Windows/Git
filenames containing:

- a right-to-left override;
- left-to-right isolate and pop-isolate markers;
- a right-to-left mark;
- a zero-width space;
- ordinary combining marks, precomposed Unicode, and emoji as controls.

The real WebView2 app was inspected at 520x560, 700x560, 900x720, and
1440x900.

## Finding

Invisible formatting characters were rendered literally. The path stored as
`src/invoice-<RLO>txt.exe` appeared as `src/invoice-exe.txt`, visually hiding
and reordering the extension. Zero-width and isolate markers disappeared
entirely. Tooltips, diff headings, and menu labels repeated the same ambiguous
presentation, while accessible names did not explain the controls.

## Resolution

- Presentation-only path helpers expose suspicious controls as stable
  `[U+XXXX]` tokens.
- Accessible names additionally announce the Unicode control's name, such as
  `right-to-left override, U+202E`.
- Commit Details rows, tooltips, file-diff headings, and changed-file context
  menus share the safe presentation.
- Ordinary international text, emoji, and combining marks remain untouched.
- The original path string still flows to selection, history, blame, and Git
  operations. Opening the escaped row in the real app successfully loaded the
  raw bidi filename, proving the display layer does not alter identity.
- C0/C1 controls are also escaped for repositories created on platforms that
  permit those filenames.

## Evidence

- `artifacts/commit-details-unicode-before-700.png`
- `artifacts/commit-details-unicode-after-520.png`
- `artifacts/commit-details-unicode-after-700.png`
- `artifacts/commit-details-unicode-after-900.png`
- `artifacts/commit-details-unicode-after-1440.png`
- `artifacts/commit-details-unicode-controls-after-700.png`
- `artifacts/commit-details-unicode-diff-after-700.png`
- `artifacts/commit-details-unicode-menu-after-700.png`
- matching accessibility snapshots under `artifacts/`

The final accessibility tree names the affected row and menu as
`src/invoice-[right-to-left override, U+202E]txt.exe`. All tested interactions
passed the page-error and error-console gates.

## Performance

Path escaping scans only currently rendered paths. Commit Details renders at
most ten ordinary rows or a bounded virtual window, so work remains independent
of a commit's total file count. The helper retains no map, cache, observer,
listener, or state and returns the original string when no escaping is needed.

Against the preceding committed production build, the root bundle increased
by approximately 1.70 kB raw and 0.75 kB gzip. The lazy commit-file-diff chunk
increased by approximately 0.44 kB raw and 0.24 kB gzip. CSS size did not
change.
