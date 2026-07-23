# Commit Details Error Recovery Audit

## Scope

This pass stayed inside historical commit details and covered initial loading
failure, Retry, repeated failure, refresh failure, and successful recovery.
Native checks used the disposable repository at
`artifacts/commit-details-diff-fixture`.

The failure was deterministic: after the graph loaded a new fixture commit, its
loose tree object was moved temporarily outside the object database. Opening the
row therefore exercised the real native parser and SignalR failure path. The
object was restored before Retry, and Git state was checked afterwards.

## Decisions

- An initial failure is a structured alert with a clear
  “Couldn’t load commit details” title, diagnostic detail, warning icon, and
  visible Retry action.
- A background refresh failure uses the same visual language but says
  “Couldn’t refresh commit details”, so stale content is not mistaken for an
  initial-load failure.
- Technical details wrap independently instead of widening or clipping the
  panel. The action remains visible at compact widths.
- After a successful Retry, keyboard focus moves to the loaded commit title.
  When Retry fails again, focus returns to the newly rendered Retry button.
  Normal initial loading does not steal focus.
- The loading skeleton remains hidden from assistive technology while its
  polite status supplies the useful announcement.

## Responsive And Accessibility Results

- 700×560: the alert, diagnostic hash, and Retry action remain visible in the
  compact full-workspace details view.
- 900×720: the compact breakpoint preserves the same layout without horizontal
  overflow.
- 1440×900: the side panel wraps the diagnostic cleanly while retaining the
  action at the upper right.
- Accessibility snapshots expose the failure as an alert and the restored
  subject as a heading. Native focus inspection confirmed the active element is
  that `H3` after successful recovery.
- Page-error and error-console gates stayed clean.

Evidence:

- `artifacts/commit-details-initial-failure-final-700.png`
- `artifacts/commit-details-initial-failure-final-1440.png`
- `artifacts/commit-details-initial-failure-retry-final-700.png`
- `artifacts/commit-details-initial-failure-final-700-a11y.json`
- `artifacts/commit-details-initial-failure-final-1440-a11y.json`
- `artifacts/commit-details-initial-failure-retry-final-700-a11y.json`

## Performance

The error presentation is mounted only on failure. Recovery adds three refs and
one layout effect to the already mounted details component; it performs no
repository reads, timers, polling, collection scans, or retained payload copies.
The changed path therefore has no effect on graph scrolling or steady-state list
memory.
