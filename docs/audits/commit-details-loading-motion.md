# Commit Details Loading Motion Audit

## Scope

This pass stayed within the historical commit-details loading state. It used the
disposable large-history fixture containing 100,000-line content, a 5,000-file
commit, 102 branches, and 500 displayed tags.

The loading layout was inspected at 700×560 and the loaded desktop transition
at 1440×900. Reduced motion was verified in the real WebView2 runtime by
starting its browser process with forced reduced-motion preference before page
load.

## Finding

The three loading skeleton blocks used Tailwind's `animate-pulse` without a
reduced-motion override. Adding only `motion-reduce:animate-none` was not
sufficient in the current generated stylesheet layering: native computed style
still reported the `pulse` animation.

## Decision

- Keep the restrained pulse for users who have not requested reduced motion.
- Give commit-details skeletons a narrowly scoped class.
- Disable that animation from the application stylesheet under
  `prefers-reduced-motion: reduce`.
- Preserve the existing polite `Loading commit details` status and keep all
  visual skeleton blocks hidden from the accessibility tree.
- Do not delay the request or keep the loading state mounted merely to show an
  animation.

## Native Verification

- Standard motion: computed animation was `pulse` with a two-second duration.
- Reduced motion: all three live skeleton blocks computed to `animation-name:
  none` and `animation-duration: 0s`.
- The compact screenshot shows the actual loading state while the native parser
  prepares a large commit.
- The loading status remains the only announced content; skeleton geometry is
  still `aria-hidden`.
- Page-error and error-console gates remained clean.

Evidence:

- `artifacts/commit-details-loading-reduced-motion-final-700.png`
- `artifacts/commit-details-loading-reduced-motion-final-700-a11y.json`
- `artifacts/commit-details-loading-motion-final-1440.png`
- `artifacts/commit-details-loading-motion-final-1440-a11y.json`

## Performance

The request path and component lifecycle are unchanged. This adds one static
class per skeleton and one media-query rule. It creates no JavaScript work,
listener, timer, allocation loop, retained state, or artificial loading delay.
