# Commit Details panel landmark and minimum-height audit

## Scope

This iteration stayed inside the historical Commit Details panel. It checked
the panel's native landmark semantics and its complete keyboard journey at the
shortest supported window height with dense, long, deep, and Unicode content.

The disposable repository contained a long commit body and twenty-two added
files. Its final path used ten repeated long segments followed by Japanese
characters.

## Finding

The sliding panel rendered an `<aside>`, but existing WebView2 accessibility
snapshots exposed the whole panel as a generic container. Landmark navigation
therefore could not discover or name Commit Details, even though the heading
and controls inside it remained accessible.

## Decision

- The existing aside explicitly declares `role="complementary"`.
- Its accessible name comes directly from the existing panel title.
- The heading, close control, focus management, motion, layout, and scroll
  containers are unchanged.
- No extra element, state, effect, listener, or observer was added.

## Minimum-height verification

The native host enforces a minimum height. Requests for 520×360 and 900×360
produced the shortest supported client height of 443 CSS pixels at the active
display scaling. A 1440×640 desktop case was also checked.

At every size:

- the native tree exposed exactly one `Commit Details` complementary landmark;
- the header and close action remained fixed and reachable;
- the long commit body retained its independent keyboard-scroll region;
- tab navigation scrolled the outer details content into view and entered the
  virtual Changed Files region;
- End focused the final long Unicode file and preserved its complete tooltip
  and accessible name;
- the virtual collection and outer panel scrolled independently without
  clipping or horizontal overflow.

All screenshots were visually inspected after motion settled. Every journey
passed page-error and error-console gates. The fixture was removed afterward.

Evidence:

- `artifacts/commit-details-short-height-520x360-initial.png`
- `artifacts/commit-details-short-height-520x360-end.png`
- `artifacts/commit-details-short-height-900x360-initial.png`
- `artifacts/commit-details-short-height-900x360-end.png`
- `artifacts/commit-details-short-height-1440x640-initial.png`
- `artifacts/commit-details-short-height-1440x640-end.png`
- corresponding `.json` accessibility snapshots beside each pair.

## Performance

The implementation adds two static accessibility attributes to the existing
panel node. Production output moved from 740.22 kB / 236.98 kB gzip to
740.26 kB / 236.99 kB gzip. CSS stayed 110.89 kB / 18.19 kB gzip. Runtime DOM
count, animation, request behavior, retained state, and virtualization are
unchanged.
