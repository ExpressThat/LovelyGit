# Commit Details Metadata And Actions Audit

## Scope

This iteration stayed within the commit-details panel. It covered metadata
layout, signature states, copy actions, compact keyboard behavior, and
persistent-cache correctness. Repository-management and other app surfaces
were intentionally excluded.

## Fixture

The disposable repository
`artifacts/commit-details-metadata-fixture` contains an initial commit followed
by commits with synthetic OpenPGP, SSH, X.509, and unknown signature headers.
Its OpenPGP commit also contains a deliberately long subject, author name,
email address, body, Unicode text, and uninterrupted token.

The native app used the isolated data directory
`artifacts/commit-details-metadata-appdata`. No user-owned repository was
opened or modified.

## Sizes And States

The panel was inspected in the native WebView2 app at 125% Windows scaling:

- 700 x 560: compact full-screen panel, long OpenPGP metadata, copy feedback,
  keyboard focus, Escape close, and focus restoration.
- 900 x 720: SSH signature and intermediate compact layout.
- 1250 x 800: unknown signature and constrained desktop split layout.
- 1440 x 900: OpenPGP and X.509 signatures, long metadata wrapping, copy
  actions, empty file state, and warm-cache restart behavior.

Screenshots and accessibility snapshots are stored under `artifacts/` with the
`commit-details-metadata-` prefix.

## Findings And Decisions

### Compact focus

Opening compact commit details previously left keyboard focus on the graph row
hidden beneath the full-screen panel. The close action now receives focus,
Escape closes the compact panel, and focus returns to the exact graph row.
Desktop behavior deliberately remains unchanged so rapid commit browsing does
not move focus away from the graph.

The close action now exposes the contextual accessible name and tooltip
`Close commit details`.

### Signature cache

Fresh native-parser responses displayed signature types correctly, but cached
commit details silently lost `SignatureKind` after an app restart. The cache
model and both mapping directions now preserve the enum. Cache schema version
7 invalidates older entries once because they cannot recover the omitted
metadata.

The regression check populated the OpenPGP details cache, restarted LovelyGit
with the same isolated data directory, selected the commit again, and observed
both the graph signature badge and the details signature badge. Page-error and
error-console gates remained clean on both launches.

### Metadata and actions

Long subjects, names, addresses, bodies, Unicode, and uninterrupted tokens wrap
without clipping or pushing the copy actions outside the panel. The four copy
actions remain distinct and the full-hash action reports `Commit hash copied`
through the existing toast. Signature labels consistently explain that
presence is detected but cryptographic validity is not verified.

No layout change was required for these states. The iteration adds no recurring
listener, polling loop, backend request, or large retained frontend state.
