# Commit Details: Discard Confirmation

## Scope

This iteration stayed inside Commit Details and audited the destructive
Working Changes confirmation. A disposable repository under
`artifacts/commit-details-discard-audit` contained six tracked modifications,
six long multilingual untracked paths, and one valid filename containing a
right-to-left override.

The real WebView2 app was exercised at 520×560, 700×560, 900×720, and
1440×900 physical pixels. The checks covered Discard All, a single selected
untracked file, Escape cancellation, keyboard focus restoration, and one
confirmed deletion in the disposable repository.

## Findings

- Discard All opened a dialog titled `Discard selected changes?`, even though
  the operation did not represent a selection.
- The first five preview entries were all tracked. The permanent deletion of
  seven untracked files was hidden behind `...and 8 more`.
- WebView2 dropped the preview's implicit list and list-item semantics after
  the application CSS reset.
- Truncated paths had no complete visual tooltip, and an invisible
  bidirectional control could make a filename misleading.

## Decisions

- The heading now reports the exact operation size, such as
  `Discard 13 changes?` or `Discard 1 change?`.
- The description quantifies tracked and untracked outcomes independently.
  It explicitly says that untracked files are permanently deleted from disk.
- The preview is a named list with explicit WebView2 list and list-item roles.
  Its summary announces the number of additional entries not shown.
- Every preview path keeps its complete identity in a tooltip. Unsafe control
  characters use the shared `[U+XXXX]` visual form and descriptive accessible
  name without changing the raw path sent to Git.
- Cancel remains the initial focus target. Escape and successful confirmation
  both return focus to the stable Discard All action.

## Safety Verification

The selected `untracked-invoice-[U+202E]txt.exe` entry was confirmed in the
native app. Git proved that only this disposable file was deleted: all six
tracked modifications and the other six untracked files remained. The panel
refreshed from 13 to 12 changes, removed the selected row, and re-enabled its
controls.

## Evidence

- `artifacts/commit-details-discard-before-700x560.png`
- `artifacts/commit-details-discard-after-520x560.png`
- `artifacts/commit-details-discard-after-700x560.png`
- `artifacts/commit-details-discard-after-900x720.png`
- `artifacts/commit-details-discard-after-1440x900.png`
- `artifacts/commit-details-discard-hostile-after-520x560.png`
- `artifacts/commit-details-discard-confirmed-520x560.png`
- Matching accessibility snapshots use the same names with a `.json` suffix.

Every final journey passed page-error and error-console gates. The smallest
dialog measured equal client and scroll widths, so the hostile paths did not
introduce horizontal page overflow.

## Performance

The dialog scans its bounded input once to count untracked files and processes
only the five rendered preview paths. It adds no effects, listeners, timers,
polling, retained collections, or per-row work outside the open dialog. The
root bundle remains 740.26 kB / 237.00 kB gzip. The lazy Working Changes chunk
moved from 56.62 kB / 18.30 kB gzip to 57.96 kB / 18.80 kB gzip.
