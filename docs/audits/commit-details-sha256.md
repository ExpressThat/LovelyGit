# Commit Details SHA-256 Audit

## Scope

This pass stayed inside historical Commit Details. A disposable repository
used Git's SHA-256 object format and contained:

- a root commit and added-file diff;
- two divergent ordinary commits;
- a two-parent merge;
- a long feature branch and long tag;
- deeply nested and Unicode changed-file paths.

The real WebView2 app was inspected at 520x620, 700x700, 900x760, and
1440x900.

## Results

The native parser and Commit Details UI correctly handled 64-character object
IDs throughout the tested workflow:

- the graph and details panel loaded every SHA-256 commit;
- the merge exposed both parents and switched comparisons correctly;
- parent-relative changed-file lists contained the expected files;
- the root commit compared against the SHA-256 empty tree;
- root and merge file diffs rendered their real content;
- Copy Hash produced the exact 64-character commit ID;
- long and Unicode paths retained their existing truncation and accessible
  names;
- every size had zero document-level horizontal overflow.

The compact layouts used the expected full overlay, while 1440 pixels retained
the resizable side-panel layout. Every native run passed the page-error and
error-console gates.

## Decision

No production UI or parser change was justified. Existing object-format-aware
paths and bounded Commit Details presentation already produce the intended
result.

The audit did expose a coverage gap: primitive SHA-256 parsing was tested, but
no real-repository test proved the complete Commit Details and file-diff
pipeline. `CommitDetailsSha256Tests` now creates one reusable SHA-256 template
and verifies root details, both merge-parent comparisons, 64-character parent
identities, and root/merge diffs.

## Evidence

- `artifacts/commit-details-sha256-520.png`
- `artifacts/commit-details-sha256-before-700.png`
- `artifacts/commit-details-sha256-parent2-700.png`
- `artifacts/commit-details-sha256-root-700.png`
- `artifacts/commit-details-sha256-diff-700.png`
- `artifacts/commit-details-sha256-900.png`
- `artifacts/commit-details-sha256-1440.png`
- matching accessibility snapshots under `artifacts/`

## Performance

Production runtime, bundles, CSS, listeners, requests, and allocations are
unchanged. The regression uses `RepositoryTemplate<TState>` so its Git setup
runs once per test host and each test receives an isolated copy under the
official owned temporary root.
