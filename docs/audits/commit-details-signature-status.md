# Commit Details Signature-Status Audit

## Scope

This pass stayed centered on historical Commit Details and its shared compact
signature badge. A disposable repository contained five hand-authored commit
objects covering:

- no signature header;
- an unrecognized signature header;
- OpenPGP signature presence;
- SSH signature presence;
- X.509 signature presence.

The real WebView2 app was inspected at 520x620, 700x650, 900x700, and
1440x900. Every detected type and its accessibility-tree representation were
checked.

## Finding

LovelyGit classifies signature *presence* but does not cryptographically verify
the payload. The badge nevertheless used a rosette checkmark, success-like
primary styling, and accessible names such as `Signed commit (SSH)`. Only a
mouse tooltip disclosed that verification had not occurred. This could lead
both sighted and assistive-technology users to interpret detection as trust.

## Resolution

- The checkmark was replaced with the unmodified Tabler `signature` glyph from
  the project's pinned MIT-licensed icon source.
- Known types now display `SSH · unverified`, `OpenPGP · unverified`, or
  `X.509 · unverified`.
- Unknown types display `Signature · unverified`.
- Neutral muted styling replaces success-like emphasis.
- Accessible names explicitly state both facts, for example:
  `SSH signature present; cryptographic verification not performed`.
- The tooltip uses the same complete statement instead of carrying information
  unavailable to keyboard or screen-reader users.
- Unsigned commits continue to render no badge.
- Compact graph badges use the same honest accessible names and signature
  glyph, preserving consistency for the shared component.

## Evidence

- `artifacts/commit-details-signature-before-520.png`
- `artifacts/commit-details-signature-after-ssh-520.png`
- `artifacts/commit-details-signature-after-unknown-520.png`
- `artifacts/commit-details-signature-after-x509-700.png`
- `artifacts/commit-details-signature-after-x509-900.png`
- `artifacts/commit-details-signature-after-x509-1440.png`
- accessibility snapshots for SSH, OpenPGP, X.509, and unknown states under
  `artifacts/`

The longest visible badge remained on one line at every tested size. Every
native run passed the page-error and error-console gates.

## Performance

This change adds no state, effects, requests, listeners, observers, timers, or
runtime branching beyond the existing bounded kind lookup.

Against the preceding committed production build, the root bundle increased
by approximately 0.08 kB raw and 0.02 kB gzip. The shared SVG sprite increased
by approximately 0.26 kB raw and 0.09 kB gzip. Removing the superseded
success-style classes reduced CSS by approximately 0.18 kB raw and 0.02 kB
gzip. Lazy chunks did not increase.
