# Commit Details Multi-Conflict Layout Audit

## Scope

This iteration stayed inside Commit Details and its conflict-resolution
drill-in. A disposable merge fixture supplied:

- eight simultaneous conflicted files;
- one ordinary unstaged edit and one staged merge addition;
- exceptionally long current and incoming branch names;
- long nested TypeScript, C#, Markdown, and Unicode paths.

The real WebView2 app was checked at 520×560, 700×560, 900×720, and
1440×900.

## Findings

The Working Changes layout passed its multi-conflict pressure test:

- the conflict section remained capped and independently scrollable;
- all eight files remained keyboard reachable;
- the staged and unstaged sections stayed visible;
- Continue remained disabled with operation-specific guidance;
- long paths truncated without creating document-level horizontal overflow.

Opening a conflict exposed a compact-header defect. The filename and every
action previously shared one fixed 48 px row. At 520 px, the action controls
collapsed the filename region to only a few pixels, leaving users unable to
identify the file being resolved.

## Decisions

- Let the merge header grow beyond 48 px when its contents need another row.
- Keep a minimum-width, flexible file-identity group containing the warning
  icon, complete tooltip, visible filename, and conflict count.
- Keep encoding, external tool, Save & stage, and Close in one non-splitting
  action group.
- Use ordinary flex wrapping based on the resolver's actual available width.
  This handles both a full-width compact window and the half-width resolver
  beside Working Changes at a large window without relying on global viewport
  breakpoints.
- Preserve the existing controls, order, button labels, diff colors, and
  keyboard behavior.

At 520 and 700 px the file identity and actions occupy two rows. At 900 px
they return to one row. At 1440 px the resolver and Working Changes can remain
side by side while the filename retains a useful visible segment and its full
tooltip.

## Native Verification

- The eight-file conflict section measured 128 px high with internal scrolling
  from 102 px client height to 168 px content height.
- Tab moved from the first long conflict path to the second Unicode path.
- Scrolling exposed the final conflict without moving the other file sections.
- Opening the first conflict retained more than 200 px for its identity at
  520 px and produced no document-level horizontal overflow.
- Selecting the long Japanese conflict from the side-by-side 1440 px layout
  updated the resolver and preserved its full accessible identity.
- All tested sizes passed page-error and error-console gates.

Evidence:

- `artifacts/commit-details-multi-conflict-before-520.png`
- `artifacts/commit-details-multi-conflict-after-520.png`
- `artifacts/commit-details-multi-conflict-after-700.png`
- `artifacts/commit-details-multi-conflict-after-900.png`
- `artifacts/commit-details-multi-conflict-after-1440.png`
- `artifacts/commit-details-multi-conflict-unicode-1440.png`
- matching `*-a11y.json` accessibility snapshots

## Performance

The change adds no state, effects, listeners, observers, measurements, or
repository work. Flex wrapping is handled by normal layout only when the
header is mounted. The root bundle remains 734.54 kB and moves from 234.93 to
234.94 kB gzip. The lazy conflict-resolution chunk moves from 44.67 kB /
15.47 kB gzip to 44.99 kB / 15.55 kB gzip.
