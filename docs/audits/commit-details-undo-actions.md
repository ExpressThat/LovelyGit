# Commit Details Undo And Commit-Option Audit

## Scope

This iteration stayed inside the Working Changes commit composer. It covered
the Undo Last Commit confirmation, cancellation and successful mutation,
long preview content, post-dialog focus, amend mode, signing, and compact
action layout.

The native WebView2 app was checked at 700 x 560, 900 x 720, 1250 x 800, and
1440 x 900 physical pixels with 125% Windows scaling.

## Fixture

The disposable `artifacts/commit-details-diff-fixture` repository received an
empty commit with a deliberately long subject and body. Its existing two
staged files and three working-tree entries remained in place, including one
path with both staged and unstaged edits.

LovelyGit used the isolated
`artifacts/commit-details-composer-appdata` data directory. No user-owned
repository or application database was opened or modified.

## Findings And Decisions

### Undo preview

The preview remains bounded at every tested size. Its subject truncates beside
the short hash and its body clamps to three lines, preserving the explanation,
remote-divergence warning, and both actions. The complete subject and body are
now available through native title text without expanding the dialog.

Cancel is the initial focus target. Escape and Cancel leave HEAD unchanged.
The confirmation does not imply deletion: its copy explicitly states that the
commit's files stay staged and existing working changes remain.

### Focus restoration

The controlled alert dialog originally lost focus after closing because it
was not mounted through a Base UI trigger. Capturing the opening element fixed
cancellation, but a successful undo refresh replaced that button node.

The workflow now owns a stable React ref to the Undo Last Commit action.
Cancellation restores immediately. Successful undo restores after the dialog
has closed, repository reconciliation has completed, and the button is enabled
again. The layout effect resolves the current rendered node before paint; it
does not query the document or install a listener.

Native verification observed the enabled Undo Last Commit button as the active
element after Escape at all four sizes and after a completed undo at 700 x 560.

### Mutation safety

The real disposable workflow moved HEAD from
`dea22b702fdd5afbab526bb4160484157af2dad4` to its exact first parent
`4f079e1f5168a9c80f882a5bb4bd82da29901afe`. Both staged files, all three
working-tree entries, and the untracked file remained present. The undone
subject and body were restored into the composer draft.

### Amend and signing

Amend mode and commit signing were enabled at both 700 x 560 and 1440 x 900.
Their switches expose checked state and complete labels, the history-rewrite
warning remains visible, the action changes to `Amend commit`, and compact
layout retains access through the existing panel scrollbar. No commit was
created because signing configuration is machine-specific.

## Evidence

- `artifacts/commit-details-undo-dialog-final-700.png`
- `artifacts/commit-details-undo-dialog-final-900.png`
- `artifacts/commit-details-undo-dialog-final-1250.png`
- `artifacts/commit-details-undo-dialog-final-1440.png`
- `artifacts/commit-details-undo-completed-focus-final-700.png`
- `artifacts/commit-details-amend-sign-final-700.png`
- `artifacts/commit-details-amend-sign-final-1440.png`

Accessibility snapshots accompany the compact, near-breakpoint, desktop,
completed-undo, and commit-option states. Every final native journey passed
the page-error and error-console gates.

## Performance

The root bundle remains 726.39 kB and changed from 232.59 kB to 232.57 kB
gzip. The lazy Working Changes chunk increased from 50.98 kB / 16.15 kB gzip
to 51.53 kB / 16.35 kB gzip. The change adds one button ref and a bounded
layout effect that runs only after an undo mutation. It adds no listener,
observer, timer, request, or retained collection.
