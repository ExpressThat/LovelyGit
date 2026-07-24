# Commit Details Working-File Discoverability Audit

## Scope

This iteration stayed inside the Working Changes portion of Commit Details. It
used a disposable repository containing 15 unstaged and 12 staged files,
including long nested paths, an untracked file, a missing-final-newline edit,
and names long enough to truncate at compact widths.

The real WebView2 app was checked at 520×560, 700×560, 900×720, and 1440×900.

## Findings

- Every row-level Stage or Unstage control used `display: none` until pointer
  hover.
- Hidden controls were skipped by keyboard navigation and unavailable to touch
  users.
- Every control was announced only as `Stage` or `Unstage`, so repeated rows
  could not be distinguished in a screen-reader control list.
- Showing the old hover label changed the space available to the path.
- Zero-value `+0 -0` figures repeatedly consumed width at compact sizes.
- Working-tree file triggers relied on descendant text rather than an explicit
  summary of path, status, binary state, additions, and deletions.

## Decisions

- Keep one compact row action permanently visible. It uses the same stage and
  unstage icons as the bulk controls, with established emerald and amber
  semantics.
- Give every action a path-specific accessible name and tooltip, such as
  `Stage src/file.ts`.
- Keep the action in normal tab order immediately after its file trigger.
- Preserve non-zero statistics with locale grouping and existing diff colors.
- Omit only zero/zero visual figures; the file trigger's accessible name still
  states the exact values.
- Give every file trigger an explicit semantic name containing its complete
  display path, status, binary state when applicable, additions, and deletions.

The change does not add effects, listeners, retained row state, requests, or
repository scans.

## Native Verification

- Before the change, CMG measured several row actions as `display: none` with
  no accessible name. Tab moved from the first file directly to the next
  file's checkbox.
- After the change, Tab moves from the file trigger to
  `Stage missing-final-newline.txt`.
- Long Stage and Unstage names are present in accessibility snapshots at every
  tested size.
- The 520 px layout has no document-level horizontal overflow and no zero-value
  stat clutter.
- A real Stage then Unstage round trip changed only
  `missing-final-newline.txt`; direct Git inspection proved its exact index and
  working-tree state after each action.
- All four sizes passed page-error and error-console gates.

Evidence:

- `artifacts/commit-details-file-actions-before-700.png`
- `artifacts/commit-details-file-actions-after-520.png`
- `artifacts/commit-details-file-actions-after-700.png`
- `artifacts/commit-details-file-actions-after-900.png`
- `artifacts/commit-details-file-actions-after-1440.png`
- matching `*-a11y.json` accessibility snapshots

## Performance

The root production bundle remains 734.54 kB and moves from 234.94 to
234.93 kB gzip. The lazy Working Changes chunk moves from 52.77 kB /
16.87 kB gzip to 53.57 kB / 17.22 kB gzip. Zero/zero rows render three fewer
stat elements and two icon elements instead of a text node, a net reduction of
one element per visible zero-stat row. The virtualized collection size,
overscan, row height, and request behavior are unchanged.
