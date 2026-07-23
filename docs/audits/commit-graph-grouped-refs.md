# Commit Graph and Grouped Refs Audit

## Scope

This iteration audited the virtualized commit graph and grouped-reference
preview in the native WebView2 app. Its disposable repository contained 100
commits, 211 total refs, a head commit with 169 refs represented by 120 visual
groups, a 24-lane merge, long branch and tag names, a 500-character subject,
and an unusually long author.

The graph was checked at 1440×900, 900×700, and 700×560 with the refs panel
both open and hidden.

## Decisions

- Keep the visible ref as the hover and focus trigger. The adjacent `+n`
  remains informational and now yields space first when a very narrow Branch
  column cannot display both.
- Describe the count as “reference groups.” Local and remote forms can share
  one visual group, so calling the group count a raw reference count is
  inaccurate.
- Give the grouped-ref preview a useful 20 rem preferred width, bounded by
  Base UI's available viewport width. Long names remain truncated with their
  complete title, while the popup shifts inside compact windows without
  producing page overflow.
- Keep large previews virtualized. The 120-group fixture rendered only the
  visible window and retained the custom vertical scrollbar.
- Separate the ref control from the commit selection button. The ref column is
  reserved for ref interaction; the Graph, Commit Message, Hash, and Author
  columns remain one full keyboard- and pointer-selectable commit control.
  This removes invalid nested interactive semantics without duplicating tab
  stops.
- Expose the wide-lane control as a horizontal ARIA scrollbar with current,
  minimum, and maximum values. Arrow keys move by 48 px, Page keys move by
  most of the viewport, and Home/End reach the bounds.

## Evidence

- `artifacts/commit-graph-grouped-after-1440-final.png`
- `artifacts/commit-graph-grouped-after-900-final.png`
- `artifacts/commit-graph-grouped-after-700-final.png`
- `artifacts/commit-graph-wide-lanes-after-1440.png`
- `artifacts/commit-graph-wide-lanes-after-700-final.png`
- Matching accessibility snapshots and grouped-preview GIFs are stored beside
  the screenshots.

The compact preview retained a 45 px CSS trigger, a 240 px popup inside a
546 px WebView, zero page overflow, and zero nested interactive controls.
Keyboard testing moved the 24-lane scrollbar from 0 to 144 px with three
ArrowRight presses and reached its compact maximum with End.

The root production bundle moved from 720.09 kB / 230.24 kB gzip to
721.77 kB / 230.85 kB gzip. No per-row state, observer, or event subscription
was added; the keyboard logic exists once on the graph scrollbar and grouped
preview virtualization is unchanged.

Final native diagnostic gates reported zero page errors and zero error-level
console entries at every tested size. The fixture was purpose-built under
`artifacts/`; no user repository was used.
