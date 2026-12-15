# Visual and Accessibility Audit

This is the durable coverage ledger for LovelyGit's application-wide visual,
responsive, and accessibility review. Update it in the same commit as each
completed audit iteration.

## Evidence Standard

Each completed surface must have:

- Native WebView2 verification through CMG at representative large, medium,
  and small window sizes.
- Purpose-built disposable repositories covering long, empty, Unicode, and
  high-count data where the surface displays repository content.
- Keyboard and accessible-name checks for every interactive control added or
  changed.
- Page-error and error-console gates after lazy overlays and risky actions.
- Automated regression tests for every behavior changed.
- Screenshots or accessibility snapshots under `artifacts/` when they are
  useful review evidence.

`Not started` means the surface has not yet received this systematic audit.
Existing tests or previous screenshots do not count unless they cover the
matrix above.

## Coverage Matrix

| Surface | Responsive | Edge-case content | Keyboard/a11y | Diagnostics | Status |
| --- | --- | --- | --- | --- | --- |
| Repository tabs and shell | Complete | Complete | Complete | Complete | Audited |
| Top navigation and branch control | Complete | Complete | Complete | Complete | Audited |
| New tab and recent repositories | Pending | Pending | Pending | Pending | Not started |
| Clone repository flow | Pending | Pending | Pending | Pending | Not started |
| Initialize repository flow | Pending | Pending | Pending | Pending | Not started |
| Refs sidebar and worktrees | Complete | Complete | Complete | Complete | Audited |
| Commit graph and grouped refs | Complete | Complete | Complete | Complete | Audited |
| Commit context menus | Pending | Pending | Pending | Pending | Not started |
| Branch and tag context menus | Tag checkout | Tag checkout | Partial | Tag checkout | [In progress](docs/audits/review-tag-checkout.md) |
| Commit details panel | Complete | Complete | Complete | Complete | Audited |
| Working changes panel | Complete | Complete | Complete | Complete | Audited |
| Commit file diffs | Complete | Complete | Complete | Complete | Audited |
| Working-tree diffs | Complete | Complete | Complete | Complete | Audited |
| Conflict resolution | Pending | Pending | Pending | Pending | Not started |
| Stash workflows | Pending | Pending | Pending | Pending | Not started |
| Branch comparison | Pending | Pending | Pending | Pending | Not started |
| Commit comparison | Pending | Pending | Pending | Pending | Not started |
| File history and blame | Pending | Pending | Pending | Pending | Not started |
| Interactive rebase | Pending | Pending | Pending | Pending | Not started |
| Reflog and bisect | Pending | Pending | Pending | Pending | Not started |
| Remote manager and sync controls | Pending | Pending | Pending | Pending | Not started |
| Patch application | Pending | Pending | Pending | Pending | Not started |
| LFS manager | Pending | Pending | Pending | Pending | Not started |
| Sparse checkout manager | Pending | Pending | Pending | Pending | Not started |
| Submodule manager | Pending | Pending | Pending | Pending | Not started |
| Settings and theme surfaces | Pending | Pending | Pending | Pending | Not started |
| Toasts, confirmations, and errors | Pending | Pending | Pending | Pending | Not started |
| Command palette and commit search | Pending | Pending | Pending | Pending | Not started |

## Completed Iterations

The [partial staging follow-up](docs/audits/partial-staging.md) records
focus, retry and scroll checks, including a limitation of the desktop
keyboard test.

### Repository Tabs, Shell, and Top Navigation

- Verified a filesystem-scale repository label, a deeply nested branch name,
  Unicode branch text, a long remote branch, a long tag, and detached HEAD.
- Verified 1440×1000, 1100×760, 900×600, and 700×600 native windows.
- Made repository actions icon-only at constrained widths while retaining
  their complete accessible names and tooltips.
- Moved the toolbar onto a deliberate second row only when one compact row
  cannot fit; no actions are hidden or moved out of keyboard reach.
- Made an externally selected ordinary repository tab scroll into view.
- Confirmed every interactive shell node has a non-empty accessible name,
  focus rings remain visible, the branch menu fits the viewport, and CMG
  reports no page or error-console failures.
- Commit: this audit iteration.

### Working Changes Panel

- [Repository recovery and live counts](docs/audits/recovery-and-working-changes.md) records the December 2026 WebView2 checks and the outstanding reverse keyboard navigation check.
- Verified 40 staged plus 58 unstaged files at 1440×1000, 1100×760, and
  900×600.
- Verified merge-in-progress presentation with one conflict, 30 staged files,
  and 46 unstaged files at the same sizes.
- Added compact virtualized rows, independently collapsible and vertically
  resizable lists, a pinned conflict section, a compact operation banner, and a
  collapsed-by-default commit composer.
- Rechecked the merge-conflict state at a 600×400 native window. When the
  combined minimum section heights exceed the panel, the outer panel now
  scrolls so staged files remain reachable without changing either list's
  independent scrolling.
- Confirmed every visible interactive node has a non-empty accessible name at
  compact and full desktop sizes.
- Verified the expanded commit composer with 40 staged and 70 working files at
  900×650 and 600×400. Its file-list minimum now prevents virtual rows from
  painting beneath the composer, while panel scrolling keeps Commit reachable.
- Verified the working-file diff drill-in and Back flow at 1440×900 and
  900×650. Compact drill-ins hide the full-screen details panel while keeping
  it mounted, so returning preserves the panel state.
- Verified clean CMG page-error and error-console gates.
- Commits: `f09bacf3` and this compact-height follow-up.

### Commit Details Panel

- Verified ordinary, empty, merge, and 2,004-file commits at 1440×1000,
  1100×760, and 900×600.
- Covered a multiline message with Unicode and an uninterrupted token, a
  binary file, spaces and Unicode in paths, a deeply nested long filename, 19
  long references, both merge parents, deferred line totals, and the bottom of
  the virtualized changed-file list.
- Prevented commit messages and reference previews from widening the details
  panel, removed horizontal changed-file scrolling, and added an explicit
  empty-commit state.
- Gave the expanded reference filter an explicit accessible name and confirmed
  every visible interactive node in the audited snapshots has a non-empty
  name.
- Verified clean CMG page-error and error-console gates.
- Commit: this audit iteration.

### Commit File Diffs

- Verified the commit-details drill-in at 1440×900, 900×720, and the
  short-height 900×520 details panel.
- Covered a 12,000-character modified line, added and deleted text, binary
  content, a missing-final-newline edit, Unicode paths, a deeply nested long
  filename, a long branch, and a tag.
- Confirmed compact drill-ins take the complete workspace while desktop keeps
  commit context beside the diff. Long content stays scrollable or wraps on
  demand without clipping the header or toolbar.
- Removed text-only display controls from binary diffs. The binary state now
  presents only its filename, status, close action, and explanatory content
  instead of controls that cannot affect it.
- Confirmed the changed-file list remains usable at short heights, every
  visible control retains an accessible name, and CMG reports no page or
  error-console failures.
- Added an explicit, accessible Before/After notice when either committed
  source lacks its final newline. It remains outside the line model, so line
  numbers, diff colors, compact payloads, and virtualization stay unchanged.
- Exact renames now appear as one `RENAMED` row with the complete
  `old path → new path` exposed in its label and title. The drill-in explains
  that content is unchanged instead of presenting an empty or misleading diff.
- Commit: this audit iteration.

## Decision Log

### Responsive Toolbar

- Preserve all repository actions instead of hiding lower-priority features at
  narrow widths. Icon-only controls keep the same `aria-label` and tooltip.
- Prefer one compact row until it cannot fit, then use two stable rows. This
  avoids horizontal scrolling in primary app chrome and prevents controls from
  overlapping without consuming desktop space.
- Keep responsive behavior CSS-driven. It adds no resize observer, viewport
  state, or render-time branching.

### Repository Tabs

- Keep the existing bounded and virtualized tab strategies.
- Scroll only the newly active ordinary tab into view. This is one immediate
  DOM action per selection change and does not add continuous measurement or
  observers.

### Long References

- The shell audit exposed horizontal scrollbars for very long sidebar refs.
  That belongs to the dedicated refs-sidebar iteration, where truncation,
  discoverability, selection, and thousands-of-refs behavior can be evaluated
  together rather than patched locally.

### Commit Details Overflow

- Wrap human-authored commit text, including uninterrupted tokens, instead of
  making the entire details panel scroll horizontally.
- Keep reference pills single-line and truncated with their complete value in
  the native title tooltip. Applying `min-width: 0` at the grid, flex row, and
  pill boundaries prevents intrinsic ref width from escaping the panel.
- Keep changed-file virtualization and its fixed 42-pixel row estimate. Hide
  horizontal overflow at the list boundary because full paths remain available
  through each row's accessible name and title; this avoids adding observers,
  measurement, or extra retained rows.
- Treat an empty commit as meaningful repository state. Show a compact
  descriptive region rather than collapsing the changed-files surface to zero
  height.

### Short Working Changes Panels

- Preserve the independently scrollable staged and unstaged sections at normal
  heights. Their bounded virtual rows keep dense repositories responsive.
- At unusually short heights, allow the containing panel to scroll rather than
  clipping a complete section below the viewport. This fallback appears only
  when the compact section minimums cannot fit and does not add observers or
  viewport-driven React state.
- While the commit composer is expanded, retain enough list height for both
  section minimums. This prevents virtual content from escaping its region;
  the existing outer fallback scroll handles the additional height.

### Compact Diff Drill-ins

- Keep the details panel mounted beneath a commit or working-file drill-in so
  list scroll, selection, and composer state survive Back.
- At compact widths, hide that panel with responsive CSS while the drill-in is
  active. The diff then receives the whole workspace without stale details
  chrome covering it; desktop continues to show both surfaces side by side.
- Let diff-toolbar groups wrap rather than introducing horizontal scrolling.
  Every existing control and accessible label remains available, and the
  behavior is CSS-only with no resize observers or viewport state.
- The production root bundle moved from 718.05 kB / 229.48 kB gzip to
  718.71 kB / 229.76 kB gzip; the working-changes lazy chunk moved from
  50.76 kB / 16.04 kB gzip to 50.84 kB / 16.07 kB gzip.

### Binary Commit Diffs

- Do not render text-layout, context, wrapping, or whitespace controls for a
  binary payload. They imply capabilities that the content surface explicitly
  says are unavailable.
- Keep the binary explanation inside the same semantic card treatment as other
  non-textual diff states, with the normal header and Close action intact.

### Missing Final Newlines

- Represent final-newline absence as two explicit response booleans rather
  than inserting synthetic diff rows or decoding compact payloads in React.
  The native check examines only the final source character, and cached diffs
  preserve the result.
- Label the sides as Before and After in a compact semantic notice above the
  rows. This is clearer than Git's bare backslash marker, works in both diff
  layouts, and does not overload red/green change colors.
- The root bundle remains 718.71 kB / 229.76 kB gzip. The already lazy-loaded
  committed-file diff chunk moves from 6.70 kB / 2.88 kB gzip to
  7.61 kB / 3.17 kB gzip.

### Exact Renames

- Pair only unique deleted/added entries with the same blob and mode. Identical
  duplicate blobs remain separate rather than receiving an arbitrary rename.
- Preserve the original path through cache and native diff reads. Long Unicode
  paths remain discoverable at 1440×900 and 900×720, and exact renames omit
  irrelevant text-layout controls.
- The root is 718.86 kB / 229.85 kB gzip; the lazy commit-diff chunk is
  8.16 kB / 3.35 kB gzip.

## Active Iteration

The commit graph and grouped refs are complete. Evidence and decisions are
recorded in
[`docs/audits/commit-graph-grouped-refs.md`](docs/audits/commit-graph-grouped-refs.md).
