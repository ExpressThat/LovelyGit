# Commit Details Stage Feedback Audit

## Scope

This pass only covered staging and unstaging feedback inside the Commit Details
Working Changes panel. The disposable fixture contained both staged and
unstaged files plus a deeply nested Japanese path, a long filename, and an
emoji.

## Baseline

- A successful row action moved the file immediately, but produced no
  persistent status for assistive technology.
- Moving a row after keyboard activation removed the focused element and left
  focus on the document body.
- Git failures were visible text but were not exposed as alerts.
- The panel did not expose its mutation-busy state.

## Decisions

- Keep the existing optimistic update; do not delay the first paint.
- Announce successful index updates with one bounded, replacing status toast.
- Expose the panel's existing busy state with `aria-busy`.
- Expose mutation failures as alerts and leave the action retryable.
- After a keyboard-triggered row action, return focus to that source list's
  header. The header stays mounted and enabled while row controls refresh.
- Do not move focus for pointer activation.

## Native Verification

CMG exercised the real WebView2 app at 700×560, 900×720, and 1440×900:

- A long Unicode/emoji file moved from Unstaged to Staged.
- `Staged 1 file` appeared as a status.
- Keyboard focus returned to the Unstaged files header.
- `aria-busy` returned to `false` after the authoritative refresh.
- Direct Git inspection confirmed that the intended path was staged.
- An artificial index lock produced an alert, re-enabled the controls, and a
  retry succeeded after the lock was removed.
- Page-error and error-console gates were clean at all three sizes.

Evidence:

- `artifacts/commit-details-stage-feedback-after-700x560.png`
- `artifacts/commit-details-stage-feedback-after-900x720.png`
- `artifacts/commit-details-stage-feedback-after-1440x900.png`
- Matching accessibility snapshots in `artifacts/`
- `artifacts/commit-details-stage-failure.json`

## Performance

The interaction keeps the existing immediate optimistic paint. The added work
is one section-header query on keyboard activation and one bounded toast after
the existing refresh; it adds no polling, effects, or per-row state. The
production root bundle remained 740.26 kB (236.99 kB gzip). The lazy Working
Changes chunk is 54.51 kB (17.56 kB gzip), down from the intermediate
54.81 kB (17.68 kB gzip) implementation that searched moving row actions.
