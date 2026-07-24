# Commit Details Composer Semantics Audit

## Scope

This pass stayed inside the expanded Commit Details commit composer. The
earlier composer audit already covered its general layout, long identity, and
scroll behavior, so this iteration concentrated on native accessibility
semantics and long commit-title guidance.

The disposable fixture contained one staged file with a long path, Japanese
characters, and an emoji. The native app was checked at 700×560, 900×720, and
1440×900 physical pixels.

## Baseline

- The expanded composer had visual title text but no heading or named section.
- WebView2's accessibility snapshot exposed the commit title and body as
  unnamed textboxes.
- Amend and signing looked labelled, but nesting Base UI switches inside a
  native label removed their switch roles from WebView2's accessibility tree.
- The visual 72-character counter was not associated with the title field.

## Decisions

- The expanded composer is now a semantic section labelled by a real heading.
  The collapsed composer exposes the same named section without mounting the
  full form.
- Title and body use explicit accessible names because WebView2 did not
  preserve their implicit wrapping-label names.
- Amend and signing switches use direct names and descriptions. They are not
  nested inside native labels because that structure hid their switch roles
  in the real WebView2 accessibility tree.
- The switch itself keeps its existing enlarged pointer target; no duplicate
  button or extra keyboard stop was introduced.
- The visible title counter remains concise. The title field now references a
  screen-reader description that reports remaining recommended characters or
  the amount over the 72-character recommendation.
- One `useId` value derives every relationship so multiple form instances
  cannot collide without retaining extra component state.

## Native Verification

At all three sizes, the final accessibility snapshots contain:

- heading: `Commit staged changes`
- textbox: `Commit title`
- textbox: `Commit body`
- switch: `Amend last commit`
- switch: `Sign this commit`

A 75-character title displayed `-3` and exposed “3 characters over the
recommended 72-character title length.” The signing switch remained operable
through its accessible switch target. Compact layouts retained outer-panel
scrolling and showed every control without horizontal overflow.

Every journey passed the page-error and error-console gates.

## Evidence

- `artifacts/commit-details-composer-semantics-after-700x560-top.png`
- `artifacts/commit-details-composer-semantics-after-700x560-bottom.png`
- `artifacts/commit-details-composer-semantics-after-900x720-bottom.png`
- `artifacts/commit-details-composer-semantics-after-1440x900-bottom.png`
- Matching accessibility snapshots in `artifacts/`

## Performance

The root production bundle remains 740.26 kB (236.99 kB gzip). The lazy
Working Changes chunk moved from 54.51 kB (17.56 kB gzip) to 55.62 kB
(18.04 kB gzip). The change adds no request, listener, observer, timer,
component state, or collection; it performs one existing-form `useId` call
and renders only short semantic strings.
