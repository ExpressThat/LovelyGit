# Commit Details Copy Feedback Audit

## Scope

This pass stayed within the copy controls in historical commit details. The
native WebView2 app used the disposable metadata fixture and exercised a long
OpenPGP subject, long author identity, Unicode body, uninterrupted token, full
hash, short hash, subject, and complete-message actions.

The compact layout was inspected at 700×560 and the desktop side panel at
1440×900.

## Finding

The modern asynchronous clipboard path retained keyboard focus. When WebView
clipboard permission was denied, however, the selection-based fallback focused
its temporary textarea. Removing that textarea left focus on the document body.
Both fallback success and complete copy failure therefore made keyboard users
lose the exact copy control they had activated.

The fallback also relied on normal completion to remove its textarea. A browser
`execCommand` exception could leave the hidden element behind and reject the
copy operation without the normal error notification.

## Decision

- Capture the currently focused element before mounting the temporary textarea.
- Always remove the textarea in `finally`.
- Restore the original connected element with `preventScroll`, whether fallback
  copy succeeds, returns false, or throws.
- Treat an `execCommand` exception as an ordinary failed fallback so the existing
  accessible error toast is still shown.
- Keep feedback in the existing toast system: success is a polite status and
  failure is an alert. Focus remains on the initiating control rather than
  moving into a transient notification.

## Verification

- Clipboard permission denied + fallback failure: the compact panel displayed
  `Could not copy commit hash`, and the active element remained
  `Copy full hash`.
- Clipboard permission denied + fallback success: the desktop panel displayed
  `Message copied`, and the active element remained `Copy message`.
- Automated coverage also proves cleanup and focus restoration when
  `execCommand` throws.
- Native page-error and error-console gates remained clean.

Evidence:

- `artifacts/commit-details-copy-failure-700.png`
- `artifacts/commit-details-copy-failure-700-a11y.json`
- `artifacts/commit-details-copy-fallback-success-1440.png`
- `artifacts/commit-details-copy-fallback-success-1440-a11y.json`

## Performance

The normal asynchronous clipboard path is unchanged. The fallback adds one
active-element reference and one bounded focus call after removing its existing
textarea. It adds no listeners, timers, retained state, repository work, or
collection traversal.
