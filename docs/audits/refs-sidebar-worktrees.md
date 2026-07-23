# Refs Sidebar and Worktrees Audit

## Scope

The native WebView2 audit used a disposable repository containing 1,002 local
branches, 1,001 remote branches, 1,001 tags, ten worktrees, a detached
worktree, and a locked worktree with a Unicode reason. Local, remote, and tag
names included long path segments and Unicode.

The sidebar was checked at 1440×900, 900×720, and 700×560. Branch, remote,
tag, and worktree context menus were opened in the real app. The Create
worktree dialog was also opened at the smallest size without invoking its
native folder picker.

## Decisions

- Use one full heading button per accordion pane. The chevron and label now
  share one focus stop and one `aria-expanded` state.
- Name each vertical divider using the two panes it affects, such as
  `Resize Branches and Remote Branches`.
- Let each virtual list own its vertical scroll. The surrounding accordion
  pane clips overflow, preventing nested scrollbars and preserving bounded
  rendering.
- Force ref and worktree rows to the pane width and hide horizontal list
  overflow. Complete names, hashes, paths, and lock reasons remain in titles
  and accessible names.
- Remove the Worktrees pane from filtered results when no worktree matches.
  A matching ref then uses all available sidebar height.
- Report the native tag-read bound explicitly. `500 max` means the displayed
  tag set reached the configured 500-tag limit; a filtered result such as
  `1/500 max` does not imply that the repository contains only 500 tags.
- Include the worktree path in the context-menu name and visible header.
  Detached worktrees are therefore distinguishable without relying on the
  shared `Detached HEAD` label.

## Performance and Resource Impact

The existing ref and worktree virtualizers remain authoritative, with no new
resize observer, per-row state, or retained DOM window. Tag-limit metadata is
two scalar response fields derived while reading the already bounded native
summary. The production root moved from 719.93 kB / 230.15 kB gzip to
720.09 kB / 230.24 kB gzip.

## Evidence

Native screenshots are stored under `artifacts/refs-sidebar-*`, including
large, medium, small, Unicode-filter, bounded-tag, context-menu, and compact
Create worktree states. Accessibility snapshots cover the large and smallest
sidebars, the path-qualified worktree menu, and compact dialog.

Every changed lazy menu opened successfully. The final page-error and
error-console gates both reported zero entries. The fixture was created under
`artifacts/`; LovelyGit and other user repositories were never selected for
the workflow.
