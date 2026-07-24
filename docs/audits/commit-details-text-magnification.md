# Commit Details text-magnification audit

## Scope

This audit covers only Commit Details and its file-diff drill-in. It uses the
native LovelyGit WebView2 app and a disposable 36-file repository containing
long Unicode paths, modifications, a rename, and a deletion.

Scenarios were checked at 520, 700, 900, and 1440 physical window widths. The
WebView root font was increased from 12px to 24px to exercise 200% text
magnification without changing the viewport. Forced colors, increased contrast,
and reduced motion were also emulated.

## Findings

- Metadata, copy actions, message content, statistics, and changed-file rows
  reflow without horizontal overflow inside the Commit Details panel.
- The virtual changed-file list keeps only 14 of 36 rows mounted at 200%. End
  navigation focuses the final file and preserves its complete accessible name.
- Diff controls wrap into usable rows. File identity, close action, line
  headings, line numbers, and diff colors remain legible at the narrowest size.
- The compact diff transition previously cross-faded the whole drill-in layer.
  Its transparent first frames exposed the outgoing Commit Details rows through
  the diff header, controls, and grid, creating an unusable collision.
- The drill-in now has an opaque semantic background from its first frame and
  keeps the existing directional slide and restrained scale motion. The parent
  panel is hidden on compact screens and remains independently visible on wide
  screens.
- Close-diff focus transfer and both page-error and error-console gates remain
  clean.

## Performance

The fix is static class and Motion configuration data. It adds no React state,
effects, listeners, observers, timers, or per-row work. The production diff
chunk remains 42.91 kB (13.19 kB gzip). The main bundle changed from 739.95 kB
(236.84 kB gzip) to 740.01 kB (236.92 kB gzip).

## Deferred outside this scope

At 200% text size the global top navigation can overlap at some widths, and the
underlying commit graph can widen the document at the smallest viewport. Neither
surface is part of Commit Details, so they are recorded for the later global
responsive-layout audit rather than changed here.
