# Commit Details Git Object-Type Audit

## Scope

This iteration stayed inside historical Commit Details. A disposable
repository contained one commit with three long extensionless paths:

- a regular file changed to a submodule/gitlink (`100644` to `160000`);
- a regular file changed to a symbolic link (`100644` to `120000`);
- a content-identical file made executable (`100644` to `100755`).

The real WebView2 app was checked at 520x560, 700x560, 900x720, and
1440x900. The file list, accessible names, icons, long-path truncation,
symlink target diff, successful no-text states, and split details/diff layout
were inspected.

## Finding

LovelyGit previously flattened Git object metadata into generic file states:

- a gitlink appeared as `TYPECHANGED BINARY`;
- a symbolic link appeared as an unexplained `TYPECHANGED` file;
- an executable-bit-only change appeared as `MODIFIED` with `+0 -0`;
- opening the gitlink produced the ordinary unsupported-binary message;
- opening the mode-only change produced an unexplained no-text result.

The paths and statistics remained responsive, but those labels were
misleading to both sighted and screen-reader users.

## Decisions

- Classify object transitions once from the already-parsed tree modes:
  `SubmoduleChanged`, `SymlinkChanged`, `ModeChanged`, or the existing
  ordinary statuses.
- Reuse that classifier in commit details and commit-file diff preparation so
  both surfaces agree without another object read or Git process.
- Give submodules, symlinks, and executable-mode changes distinct Box, Link,
  and Terminal-style icons from the existing LovelyGit icon set.
- Present human-readable visible and accessible labels: `Submodule changed`,
  `Symbolic link changed`, and `File mode changed`.
- Do not call a gitlink binary. Explain that Git recorded a nested repository
  object or commit instead.
- Preserve the real red/green text diff for symlink target changes.
- Replace irrelevant diff controls for no-text mode changes with a compact
  successful status card explaining the executable-bit metadata.
- Bump the transient cache schema so old generic status strings cannot survive
  the semantic change. This rebuilds only the disposable commit cache; user
  settings and known repositories are unaffected.

## Native Verification

- At 520 px every long path truncates independently while its semantic label,
  icon, and `+/-` totals remain visible.
- At 700 and 900 px the three rows remain compact and keyboard reachable.
- At 1440 px the list and selected diff remain readable side by side.
- The symlink drill-in renders its old and new targets as a normal colored
  text diff.
- The submodule drill-in is a named `Submodule entry changed` status and does
  not expose the binary-file message.
- The mode-only drill-in is a named `File mode changed` status, omits
  irrelevant text-display controls, and explains the executable bit.
- Final page-error and error-console gates passed at every tested size.

Evidence:

- `artifacts/commit-details-object-types-before-900.png`
- `artifacts/commit-details-object-types-after-520.png`
- `artifacts/commit-details-object-types-after-700.png`
- `artifacts/commit-details-object-types-after-900.png`
- `artifacts/commit-details-object-types-after-1440.png`
- `artifacts/commit-details-symlink-diff-after-900.png`
- `artifacts/commit-details-submodule-diff-after-1440.png`
- `artifacts/commit-details-mode-diff-after-1440.png`
- matching 520, 900, and 1440 accessibility snapshots

## Performance

Classification is constant-time string comparison over tree modes already in
memory. It adds no filesystem reads, Git processes, requests, state, effects,
observers, or listeners. The root bundle moves from 734.54 kB / 234.94 kB
gzip to 734.99 kB / 235.10 kB gzip. The shared diff-content chunk moves from
41.88 kB / 13.04 kB gzip to 42.91 kB / 13.21 kB gzip, and the lazy commit
file-diff view moves from 8.72 kB / 3.58 kB gzip to 8.78 kB / 3.64 kB gzip.
