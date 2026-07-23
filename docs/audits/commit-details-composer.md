# Commit Details Commit-Composer Audit

## Scope

This iteration stayed inside Working Changes within the commit-details
workspace. It covered the collapsed and expanded commit composer, mixed staged
and unstaged lists, a path present in both index and worktree, a long untracked
path, commit identity presentation, and the identity editor.

The native WebView2 app was checked at 700 x 560, 900 x 720, 1250 x 800, and
1440 x 900 physical pixels with 125% Windows scaling. The 1250-pixel window
provided a near-breakpoint compact check; 1440 pixels exercised the desktop
side-panel layout.

## Fixture

The disposable `artifacts/commit-details-diff-fixture` repository was given
two staged files, three working-tree entries, and a deliberately long
repository-local author name and email. One file had both staged and unstaged
edits so it appeared independently in both lists.

LovelyGit used the isolated
`artifacts/commit-details-composer-appdata` data directory. No user-owned
repository or application database was opened or modified.

## Findings And Decisions

### List and composer layout

The collapsed composer remains the correct default for dense work. At the
smallest window, all five fixture rows and both list headers remain visible
while the single-row composer affordance reports the staged count.

Expanding the composer deliberately trades list height for editing space. The
staged and unstaged sections keep independent scrolling, while the panel's
outer scrollbar reaches identity, amend, signing, undo, and commit controls.
The 700-pixel layout therefore preserves access without squeezing text inputs
or introducing horizontal page scrolling. No list-layout change was needed.

### Long commit identity

The summary correctly truncates a long identity without displacing its edit
action. Its complete author identity and source description are now available
through native title text while their accessible text remains complete.

The identity dialog previously initialized its controlled fields after the
name input received focus. WebView2 consequently moved the caret and
horizontal scroll position to the end, opening the dialog on the tail of a
long author name. The dialog now initializes from the supplied identity before
autofocus and positions the initial caret at offset zero on the first focus.
Later user focus is not overridden.

Native verification measured `selectionStart: 0` and `scrollLeft: 0` for a
525-pixel-wide author value inside a 310-pixel input.

## Evidence

- `artifacts/commit-details-composer-collapsed-final-700.png`
- `artifacts/commit-details-composer-expanded-final-700.png`
- `artifacts/commit-details-composer-expanded-final-900.png`
- `artifacts/commit-details-composer-expanded-final-1250.png`
- `artifacts/commit-details-composer-expanded-final-1440.png`
- `artifacts/commit-details-identity-dialog-final-700.png`
- `artifacts/commit-details-identity-dialog-final-900.png`
- `artifacts/commit-details-identity-dialog-final-1250.png`
- `artifacts/commit-details-identity-dialog-final-1440.png`

Accessibility snapshots accompany the smallest and largest dialog checks.
Every native journey finished with clean page-error and error-console gates.

## Performance

The root bundle remains 726.39 kB and changed from 232.59 kB to 232.58 kB
gzip. The lazy commit-identity dialog increased by approximately 0.18 kB raw
and 0.08 kB gzip; the complete lazy Working Changes chunk increased by
approximately 0.02 kB raw and 0.01 kB gzip. The change adds no listener,
observer, timer, request, or retained collection.
