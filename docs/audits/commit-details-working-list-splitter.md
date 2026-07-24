# Commit Details staged/unstaged splitter audit

## Scope

This iteration stayed inside Working Changes in the Commit Details panel. A
disposable repository supplied 56 simultaneous changes: 24 staged files, 24
tracked unstaged files, and eight untracked files. Paths used deep nesting,
long descriptive names, Japanese text, and emoji.

The real WebView2 app was checked at 700×560, 900×720, and 1440×900 requested
window sizes. Both virtual file lists remained independently scrollable and
their complete paths remained available to assistive technology.

## Finding

The draggable boundary between the two lists was exposed as a generic button.
It had no orientation, current value, or description of the resulting split.
Arrow Up and Arrow Down changed the layout without preventing the browser's
default scrolling behavior. Keyboard focus revealed only a tiny unbounded
grip.

The initial target-size fix used `rem` sizing. Native measurement caught that
the configured application font size reduced the intended 24 px target to
18 CSS pixels, so target geometry must not inherit text scaling.

## Decision

- Expose the control as a focusable horizontal ARIA separator.
- Report its constrained percentage through `aria-valuemin`,
  `aria-valuemax`, `aria-valuenow`, and a plain-language `aria-valuetext` such
  as `55% unstaged, 45% staged`.
- Keep Arrow Up and Arrow Down as five-percentage-point adjustments and
  prevent their default scroll behavior only when handled.
- Give focus a bounded two-pixel ring around the grip instead of coloring the
  entire divider.
- Use an explicit 24 CSS-pixel interaction target. Negative vertical margins
  consume the existing inter-section gap, preserving the dense list layout.
- Keep pointer dragging, section collapse state, virtualization, independent
  list scrolling, and repository commands unchanged.

## Native evidence

- `artifacts/commit-details-splitter-after-700.png`
- `artifacts/commit-details-splitter-after-900.png`
- `artifacts/commit-details-splitter-after-1440.png`
- Matching accessibility snapshots use the same suffix and `.json`.

CMG asserted the 24 px native target, horizontal separator role, initial
50/50 value, 55/45 value after Arrow Down, and unchanged outer-panel scroll
position. Every size passed page-error and error-console gates. The disposable
repository was removed from LovelyGit and deleted after testing.

## Performance

The change adds no effects, observers, listeners, timers, requests, list
traversals, or retained per-row state. It performs one constant-time percentage
calculation per splitter render; dense files retain their bounded virtual
windows.

The production root remains 740.26 kB and moves from 236.99 to 237.01 kB gzip.
CSS moves from 110.89 kB / 18.19 kB gzip to 111.34 kB / 18.25 kB gzip. The
complete lazy Working Changes chunk is 54.12 kB / 17.41 kB gzip.
