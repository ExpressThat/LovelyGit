# Commit Details Scroll Reset

## Scope

This audit covers the outer scroll position of historical Commit Details when
the selected commit changes. It does not change the independently virtualized
reference or changed-file lists.

## Defect

At desktop widths, selecting another graph row reused the open details panel
and its outer scroll element. A commit opened after its predecessor had been
scrolled could begin partway down, hiding the hash, subject, author, and copy
actions. A 5,000-file commit reproduced the problem with a 120-pixel retained
offset.

## Decision

The shared details panel now receives a content identity:

- historical details use the complete commit hash;
- Working Changes uses its stable panel kind;
- changing the identity resets only the outer panel scroll to zero;
- refreshing the same commit, changing a merge parent, and opening then
  returning from a file drill-in preserve their existing panel state.

The reset is a direct bounded `scrollTop` assignment in a layout effect. It
does not animate, scan content, register a listener, or touch either virtual
list.

## Verification

A temporary second 5,000-file commit was created from existing objects in the
disposable `artifacts/general-ui-performance` repository. Its branch ref was
restored after the native journey.

- Before: `artifacts/commit-details-scroll-switch-before-1440.png`
- Desktop final: `artifacts/commit-details-scroll-switch-final-1440.png`
- Compact final: `artifacts/commit-details-scroll-switch-final-700.png`

At 1440x900, switching between two tall commit payloads reset the measured
outer offset from 120 to 0 and restored all metadata at the top. At 700x560,
closing the full-screen panel and opening another commit also started at zero.
Native page-error and error-console gates were clean.

Automated tests prove that a changed content identity resets the scroll
position while an update to the same identity preserves it.

## Performance

The implementation retains one DOM ref and one string identity. It performs a
single constant-time property assignment only when the panel opens or the
selected commit changes. It adds no requests, observers, timers, animation,
or per-row work.
