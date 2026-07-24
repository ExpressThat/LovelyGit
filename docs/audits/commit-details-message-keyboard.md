# Commit Details Message Keyboard Access

## Scope

This audit covers long commit messages in the Commit Details panel at desktop
and compact window sizes. Testing used a temporary 100-line commit in the
disposable `artifacts/general-ui-performance` repository.

## Finding

The bounded message viewer overflowed correctly, but its `pre` element had a
tab index of `-1`. Keyboard users could not focus or scroll the message.
Giving the scroll container focus was not sufficient in the native WebView2
app: PageDown and ArrowDown left `scrollTop` at zero.

## Resolution

The viewer is now a named `Commit message` region with a visible semantic focus
ring. It retains a nested `pre` for whitespace and line-break presentation.
When the region overflows, Arrow, Page, Home, and End keys move its scroll
position within clamped bounds. Messages that fit do not intercept those keys.

Automated tests cover the landmark, tab stop, wrapping, overflowing key
behavior, boundary clamping, non-overflow behavior, and empty messages.

## Native Verification

- Desktop, 1440 by 900: three ArrowDown presses moved the viewer from 0 to 60
  pixels while focus remained on the region.
- Compact, 700 by 760: PageDown moved the viewer from 0 to one visible page
  (106 pixels) while focus remained on the region.
- Both accessibility snapshots expose `region: Commit message`.
- Both journeys passed the page-error and error-console gates.

Evidence:

- `artifacts/commit-details-message-after-1440.png`
- `artifacts/commit-details-message-after-1440-a11y.json`
- `artifacts/commit-details-message-after-700.png`
- `artifacts/commit-details-message-after-700-a11y.json`

The temporary commit ref was restored after testing. No user repository was
opened or modified.

## Performance

The change adds no component state, effects, observers, or persistent
listeners. A shared event handler does constant-time arithmetic only when the
focused viewer receives one of the supported keys. The production root bundle
changed from 731.67 kB / 234.25 kB gzip to 732.34 kB / 234.39 kB gzip.
