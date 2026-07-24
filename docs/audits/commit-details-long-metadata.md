# Commit Details Long-Metadata Audit

## Scope

This pass stayed within historical Commit Details. A disposable repository
used one root commit with:

- a 515-character subject containing an uninterrupted token;
- a 253-character author name and 195-character email address;
- a 72-line body;
- an uninterrupted 489-character body line and a deeply segmented URL.

The real WebView2 app was inspected at 520x620, 700x650, 900x700, and
1440x900. Both collapsed and expanded metadata, keyboard message scrolling,
and the accessibility tree were checked.

## Finding

Text wrapped safely, but an extreme subject and identity consumed almost the
entire compact viewport before the copy actions or message. The message card
then repeated the complete subject because the raw Git message was rendered
instead of its description. Reaching stats, references, or files required
excessive outer-panel scrolling.

## Resolution

- Subjects longer than 160 displayed characters or combined identities longer
  than 120 characters use a compact preview.
- The preview limits the subject to three lines and the author/email identity
  to two lines.
- One `Show full metadata` control deliberately expands both values and reports
  its state and controlled elements through `aria-expanded` and
  `aria-controls`.
- A restrained reduced-motion-aware chevron rotation reinforces expansion
  without delaying the action or animating text layout.
- The commit-message card extracts and displays only the description beneath
  the first line. Subject-only commits no longer render a duplicate card.
- CRLF, leading blank lines, long uninterrupted body text, Unicode controls,
  and exact raw Copy Message behavior remain supported.
- The full subject and identity remain present in accessible names even while
  their visual previews are collapsed.

The thresholds avoid adding layout measurement, a resize observer, or retained
copies of the strings. Ordinary commit metadata keeps the existing layout and
does not render a disclosure control.

## Evidence

- `artifacts/commit-details-long-metadata-before-520.png`
- `artifacts/commit-details-long-metadata-after-collapsed-520.png`
- `artifacts/commit-details-long-metadata-after-expanded-520.png`
- `artifacts/commit-details-long-message-end-520.png`
- `artifacts/commit-details-long-metadata-after-collapsed-700.png`
- `artifacts/commit-details-long-metadata-after-collapsed-900.png`
- `artifacts/commit-details-long-metadata-after-collapsed-1440.png`
- `artifacts/commit-details-long-metadata-after-expanded-1440.png`
- matching accessibility snapshots under `artifacts/`

At 520 px, the 72-line message measured 371 px in both client and scroll width,
so no horizontal overflow was introduced. The final app passed page-error and
error-console gates at every tested size.

## Performance

The open panel stores one expansion boolean and performs bounded string-length
checks. Description extraction scans line boundaries once and allocates only
the displayed body slice. It adds no observer, listener, cache, timer, or
background work.

Against the preceding committed production build, the root bundle increased
by approximately 1.39 kB raw and 0.36 kB gzip. CSS increased by approximately
0.10 kB raw and 0.01 kB gzip. Lazy chunks did not increase.
