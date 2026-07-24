# Commit Details Unicode-Reference Audit

## Scope

This pass stayed within historical Commit Details. A disposable repository
attached eleven local, remote, and tag references to one commit, including
names with:

- a right-to-left override;
- left-to-right isolate and pop-isolate markers;
- a right-to-left mark;
- a zero-width space.

The collapsed preview, expanded list, filter, keyboard semantics, and
accessibility tree were inspected in the real WebView2 app at 520x560,
700x560, 900x720, and 1440x900.

## Finding

Commit Details rendered ref names literally. The remote branch stored as
`origin/feature/invoice-<RLO>txt.exe` appeared as
`origin/feature/invoice-exe.txt`, and isolate or zero-width characters
disappeared. The tooltip and accessible name repeated the ambiguous identity.

The filter also matched only the raw invisible string, so a user could not
search for the explicit control token shown by a safe UI.

## Resolution

- The filename helper is now the shared Git-name presentation utility.
- Reference pills expose suspicious characters as stable `[U+XXXX]` tokens.
- Accessible names include the ref kind and the Unicode control's spoken name,
  such as `Remote branch: ... [right-to-left override, U+202E]`.
- Tooltips, compact previews, expanded ordinary lists, and virtual lists share
  the same presentation.
- Filtering matches both the raw name and the visible escaped form, so typing
  `U+202E` finds the exact raw reference.
- Filtering computes the display form only during an active query. It does not
  allocate or retain a second collection for repositories with many refs.
- Ordinary international ref names remain unchanged.

Raw ref names remain the identity used for keys and backend operations.

## Evidence

- `artifacts/commit-details-ref-unicode-before-700.png`
- `artifacts/commit-details-ref-unicode-expanded-before-700.png`
- `artifacts/commit-details-ref-unicode-expanded-after-700.png`
- `artifacts/commit-details-ref-unicode-filter-after-700.png`
- `artifacts/commit-details-ref-unicode-after-520.png`
- `artifacts/commit-details-ref-unicode-after-900.png`
- `artifacts/commit-details-ref-unicode-after-1440.png`
- matching accessibility snapshots under `artifacts/`

All final layouts and expanded-list interactions passed the page-error and
error-console gates.

## Performance

The production root bundle increased by approximately 0.14 kB raw and
0.01 kB gzip relative to the preceding commit. Lazy chunks and CSS did not
increase. Render work remains bounded by the existing preview or virtual
window, and no state, cache, observer, or listener was added.
