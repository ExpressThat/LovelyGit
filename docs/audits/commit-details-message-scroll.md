# Commit Details Message Scroll

## Scope

This completion check covers the bounded commit-message viewer when desktop
users move between commits with long bodies.

## Verification

Two temporary 100-line commit messages were created from existing objects in
the disposable `artifacts/general-ui-performance` repository. The second
message was scrolled to a measured 400-pixel offset before selecting the first
commit.

The newly selected message measured an offset of zero and displayed its first
line. React and the browser already reset the `pre` element when its text
content changes, so this nested scroll does not leak between commits.

Evidence:

- `artifacts/commit-details-message-scroll-before-1440.png`

The temporary branch ref was restored after the journey. No user repository
was opened or modified.

## Decision

No implementation change is warranted. Adding a key, effect, ref, or
imperative reset would duplicate correct platform behavior and add state to a
path that already behaves predictably. Compact Commit Details unmounts when it
is closed before another graph selection, which likewise starts a new message
viewer at the top.

## Performance

Preserving the existing implementation adds zero bytes, allocations,
listeners, effects, or DOM work.
