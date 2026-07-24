# Commit Details Empty-Subject Audit

## Scope

This pass stayed inside historical Commit Details. A disposable repository
contained an ordinary initial commit followed by a hand-authored commit whose
first message line consisted only of spaces and whose later lines contained a
meaningful body.

The real WebView2 app was inspected at 520x620, 700x700, 900x760, and
1440x900. The empty-message state was also covered directly in the frontend
suite.

## Finding

The header treated any non-empty subject string as visible content. A
whitespace-only Git subject therefore rendered an apparently missing title and
an unnamed level-three heading, even while the meaningful message body appeared
below it.

## Decision

- A subject containing visible content remains byte-for-byte unchanged for
  presentation and copying.
- A blank or whitespace-only subject with a non-empty message displays
  `(no commit subject)`.
- A commit with no meaningful subject or message displays
  `(no commit message)`.
- The meaningful body remains in the existing commit-message region.
- Blank subjects do not create a misleading Copy Subject action; the raw
  non-empty message remains available through Copy Message.

These states are deliberate text rather than an icon or tooltip so the missing
metadata is equally clear to sighted and assistive-technology users.

## Evidence

- `artifacts/commit-details-empty-subject-before-700.png`
- `artifacts/commit-details-empty-subject-after-520.png`
- `artifacts/commit-details-empty-subject-after-700.png`
- `artifacts/commit-details-empty-subject-after-900.png`
- `artifacts/commit-details-empty-subject-after-1440.png`
- matching accessibility snapshots under `artifacts/`

Every final size exposed a named `(no commit subject)` heading, retained the
message body and copy action, introduced no document-level horizontal
overflow, and passed the page-error and error-console gates.

## Performance

The change adds two bounded `trim()` checks when rendering one selected commit.
It adds no state, effects, requests, listeners, observers, timers, or collection
work. The production root bundle increased by approximately 0.13 kB raw and
0.01 kB gzip; CSS, the icon sprite, and lazy diff chunks did not increase.
