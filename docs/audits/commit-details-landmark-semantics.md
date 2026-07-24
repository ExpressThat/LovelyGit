# Commit Details landmark semantics audit

## Scope

This iteration stayed inside historical Commit Details. It audited visually
grouped controls and empty states in existing native accessibility snapshots,
then verified the result in the real WebView2 app at 520×720, 700×720,
900×720, and 1440×900 physical pixels.

A disposable repository supplied one two-parent merge commit, an identical
tree against both parents, and eleven refs. This exercised the copy actions,
parent picker, reference summary, and zero-file state together.

## Finding

WebView2 exposed both named `<fieldset>` elements as generic containers:

- `Commit copy actions`
- `Merge commit parent`

The named References `<section>` and empty Changed Files `<section>` were also
generic nodes. Their individual buttons and text remained available, but
assistive technology could not navigate or announce the visual relationships
as groups and regions.

## Decision

- Both existing fieldsets explicitly declare `role="group"`.
- References is a named `Commit references` region.
- The zero-file Changed Files state explicitly declares `role="region"`.
- Existing legends, visible labels, buttons, and empty-state copy are
  unchanged.
- No wrapper, visual style, state, effect, event handler, or focus behavior was
  added.

## Native verification

At every tested size, the WebView accessibility tree exposed:

- one named `Commit copy actions` group;
- one named `Merge commit parent` group;
- one named `Commit references` region;
- one named `Changed files` region.

All screenshots were visually inspected after the opening transition settled.
Every run passed page-error and error-console gates. The disposable repository
was removed from LovelyGit and disk afterward.

Evidence:

- `artifacts/commit-details-landmark-semantics-520.png`
- `artifacts/commit-details-landmark-semantics-700.png`
- `artifacts/commit-details-landmark-semantics-900.png`
- `artifacts/commit-details-landmark-semantics-1440.png`
- corresponding `.json` accessibility snapshots beside each screenshot.

## Performance

The change adds static role/name attributes to four existing elements. It adds
no elements, state, listeners, observers, measurements, timers, or mounted
rows. The production root bundle moved from 740.09 kB / 236.94 kB gzip to
740.22 kB / 236.98 kB gzip. CSS remained 110.89 kB / 18.19 kB gzip.
