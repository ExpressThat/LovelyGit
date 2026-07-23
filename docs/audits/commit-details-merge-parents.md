# Commit Details Merge-Parent Audit

## Scope

This pass stayed within historical commit details. It exercised a synthetic
twelve-parent merge in the disposable repository
`artifacts/commit-details-diff-fixture` at 700, 900, 1100, 1250, and 1440
physical-pixel window widths.

Windows display scaling was 125%. The 1250-wide native window therefore
provided a 986 CSS-pixel compact viewport, while the 1440-wide window provided
a 1138 CSS-pixel desktop viewport.

## Finding

The original selector divided one row equally between every parent. At twelve
parents, each button collapsed to an ambiguous `Pare…` label. The selected
comparison was difficult to identify and later parents were impractical to
reach with a keyboard.

## Resolution

- One to four parents still divide the available width equally.
- Larger parent sets use stable 128-pixel buttons in a themed horizontal
  scroller, preserving the complete `Parent n · abc1234` identity.
- Only the selected parent is in the tab order. Arrow keys move and wrap
  between parents, while Home and End jump to the first and last parent.
- Keyboard and pointer selection scroll the chosen parent into view.
- Each button exposes a concise accessible name and retains the full hash in
  its tooltip.
- Existing selection motion remains reduced-motion aware.

## Evidence

- `artifacts/commit-details-octopus-before-700.png`
- `artifacts/commit-details-octopus-final-700.png`
- `artifacts/commit-details-octopus-keyboard-end-700.png`
- `artifacts/commit-details-octopus-final-900.png`
- `artifacts/commit-details-octopus-final-1100.png`
- `artifacts/commit-details-octopus-final-1250.png`
- `artifacts/commit-details-octopus-final-1440.png`
- `artifacts/commit-details-octopus-keyboard-end-a11y.json`

All tested native layouts retained readable commit metadata and passed the
page-error and error-console gates.

## Performance

The selector renders only the merge's parent buttons and adds no recurring
listeners or observers. One bounded effect scrolls after the selected index
changes. The production root bundle changed by approximately 0.85 kB raw and
0.35 kB gzip.
