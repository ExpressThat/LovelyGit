# Commit Details Unicode-Metadata Audit

## Scope

This pass stayed within historical Commit Details. A disposable repository
used a commit subject, author, email, and body containing:

- a right-to-left override;
- left-to-right isolate and pop-isolate markers;
- a zero-width space;
- ordinary Arabic text as an international-text control.

The real WebView2 app was inspected at 520x620, 700x560, 900x700, and
1440x900.

## Finding

Commit metadata rendered invisible formatting controls literally. The subject
stored as `Publish invoice-<RLO>txt.exe` appeared as
`Publish invoice-exe.txt`, hiding and reordering its extension. The override in
the author name also reordered text across the adjacent email field. Zero-width
and isolate markers disappeared from the message body.

## Resolution

- Commit Details exposes suspicious controls as stable `[U+XXXX]` tokens.
- The subject and author/email group use accessible names that additionally
  announce the control's Unicode name, such as
  `right-to-left override, U+202E`.
- Message conversion preserves original CR/LF layout while exposing other
  control characters.
- Ordinary Arabic and other international text remain unchanged.
- Copy Subject and Copy Message continue to use the exact raw Git strings,
  rather than the escaped presentation.
- Existing file-path and reference presentation now share the generalized
  Git-text helper.

This is a presentation-only boundary; commit identity and backend data are not
modified.

## Evidence

- `artifacts/commit-details-metadata-unicode-before-700.png`
- `artifacts/commit-details-metadata-unicode-after-520.png`
- `artifacts/commit-details-metadata-unicode-after-700.png`
- `artifacts/commit-details-metadata-unicode-after-900.png`
- `artifacts/commit-details-metadata-unicode-after-1440.png`
- matching accessibility snapshots under `artifacts/`

The final accessibility tree announces
`Publish invoice-[right-to-left override, U+202E]txt.exe` and the corresponding
author control. Every tested size passed the page-error and error-console gates.

## Performance

Escaping scans only the metadata for the currently open Commit Details panel.
It adds no retained state, cache, observer, listener, or list traversal and
returns the original string when no escaping is needed.

Against the preceding committed production build, the root bundle increased
by approximately 0.79 kB raw and 0.40 kB gzip. Lazy chunks and CSS did not
increase.
