# Commit Details File Keyboard Navigation

## Scope

This audit stayed inside the historical Commit Details changed-file list. It
used the disposable `artifacts/general-ui-performance` repository's 5,000-file
commit and exercised the real WebView2 app at 1440 by 900 and 700 by 560.

## Finding

The changed-file list retained an efficient virtual window, but its 210,000
pixel scroll viewport had a tab index of `-1`, no accessible name, and only 14
rows mounted. Keyboard users could activate the initially mounted rows, but
could not directly navigate the complete 5,000-file collection.

## Resolution

- The virtual viewport is a named `Changed files keyboard navigation` region.
- Arrow Up and Arrow Down move one file, Page Up and Page Down move ten files,
  and Home and End reach the collection boundaries.
- Navigation enters at the first currently visible row.
- Modifier-key combinations remain untouched.
- Focus crosses virtual-window boundaries and stays on the requested file.
- Existing Context Menu-key actions still open file history and blame, and
  Escape restores focus to the originating file.
- Ordinary lists of ten files or fewer retain their direct button tab order.

The list was split into focused layout, row, and virtual-navigation components
so each first-party file remains below the 250-line limit.

## Native Verification

At both sizes, Arrow Down focused file 1, Page Down focused file 11, and End
focused `group-049/file-04999.txt` at position 5,000. The viewport ended at
scroll offset 209,580 while retaining only 14 mounted file buttons.

The final accessibility snapshots expose the navigation viewport as a named
region and the last file as a named button. Both journeys passed page-error
and error-console gates.

Evidence:

- `artifacts/commit-details-files-keyboard-after-1440.png`
- `artifacts/commit-details-files-keyboard-after-1440-a11y.json`
- `artifacts/commit-details-files-keyboard-after-700.png`
- `artifacts/commit-details-files-keyboard-after-700-a11y.json`

No user repository was opened or modified.

## Performance

Virtualization remains bounded at 14 mounted buttons in the measured journey.
The change adds no component state, observers, timers, or persistent
listeners. In-window focus is immediate; crossing a virtual boundary retries
focus for at most two animation frames. The production root bundle changed
from 732.34 kB / 234.39 kB gzip to 733.80 kB / 234.86 kB gzip. CSS size did
not change.
