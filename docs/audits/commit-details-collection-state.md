# Commit Details Collection State

## Scope

This audit covers state retained by the References and Changed Files
collections when desktop users move between historical commits or merge
parents.

## Defects

The panel reused both collection component instances after a successful commit
change:

- an expanded reference search for `does-not-exist` reappeared on a later
  commit and hid all 600 of its valid references;
- a 5,000-file list retained a 2,000-pixel offset and opened the later commit
  at file 48 instead of file 0.

The outer details panel was already at the top, so these were independent
child-scroll and child-filter leaks.

## Decision

Collection identity now follows the data each collection represents:

- References are keyed by commit hash. Expansion, filter text, and virtual
  scroll reset only after selecting another commit.
- Changed Files are keyed by the loaded response hash and comparison-parent
  index. File scroll resets after a successful commit or parent change.
- An in-flight or failed parent request retains the previous loaded identity,
  so it cannot erase useful state while the previous content remains visible.
- Reference state survives a parent change because references belong to the
  commit rather than to its comparison parent.

Using React mount identity avoids effects, subscriptions, collection scans,
and imperative virtualizer coordination.

## Verification

The disposable `artifacts/general-ui-performance` repository supplied two
5,000-file commits and 600 exact references. Its temporary branch ref was
restored after testing.

- Before combined leak:
  `artifacts/commit-details-file-scroll-state-before-1440.png`
- Final:
  `artifacts/commit-details-collection-state-final-1440.png`

The final 1440x900 native journey returned to a collapsed reference preview,
removed the stale filter, displayed file 0, and measured the changed-file
scroll offset at zero. Page-error and error-console gates were clean.

Automated coverage verifies commit changes reset both collections, while a
merge-parent change resets only Changed Files and preserves the commit-level
reference filter.

## Performance

The change adds two primitive React keys. It adds no component around a row,
request, effect, listener, observer, timer, cache, collection pass, or retained
copy of either large collection. Virtualized rendering bounds remain
unchanged.
